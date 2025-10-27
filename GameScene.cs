// ==========================================
// File: GameScene.cs 
// ==========================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BubbleBobble
{
    public partial class GameScene : UserControl
    {
        public event Action<int, int, bool> ResultReady; // score, seconds, win
        public event Action<bool> GameEnded;
        public bool IsCoop2P { get; set; } // true면 2P 활성화

        // ===== 1P 상태 =====
        PictureBox p1;
        int p1Speed = 5, p1Gravity = 1, p1Jump = 17, p1Vy = 0, p1Facing = 1;
        bool p1Left, p1Right, p1OnGround, p1Respawn, p1Invuln;
        int p1ShootCd, p1ShootTicks, p1RespawnMs, p1InvulnMs;
        Point p1RespawnPoint = new Point(100, 80); // LoadStage에서 좌하단 앵커로 재설정
        int p1Lives = 3;

        // ===== 2P 상태 =====
        PictureBox p2;
        int p2Speed = 5, p2Gravity = 1, p2Jump = 17, p2Vy = 0, p2Facing = -1;
        bool p2Left, p2Right, p2OnGround, p2Respawn, p2Invuln;
        int p2ShootCd, p2ShootTicks, p2RespawnMs, p2InvulnMs;
        Point p2RespawnPoint = new Point(160, 80); // LoadStage에서 우하단 앵커로 재설정
        int p2Lives = 3;

        // ===== 공통 =====
        int prevLeft, prevTop;
        int score = 0;
        Label lblScore, lblTimer, lblLives1, lblLives2, lblCombo;
        readonly Stopwatch stageSw = new Stopwatch();
        int stageSeconds = 30;
        bool gameEnded = false, timeUp = false;
        readonly Timer gameTimer = new Timer();

        // 콤보
        float comboMul = 1.0f; int comboTicks = 0;
        const int ComboWindowTicks = 90; const float ComboStep = 0.2f; const float ComboMax = 3.0f;
        Panel comboBg, comboFill;

        // 적/버블
        enum EnemyState { Normal, Trapped, Fruit }
        class Enemy { public PictureBox pb; public int dir; public int vy; public bool onGround; public EnemyState st; public int stTicks; public int baseSpd; public int aiTicks; }
        class Bubble { public PictureBox pb; public int dir; public int life; public int owner; } // owner: 1 or 2
        readonly List<Enemy> enemies = new List<Enemy>();
        readonly List<Bubble> bubbles = new List<Bubble>();
        const int TrappedDur = 120, TrappedUp = -2, BubbleLife = 120;
        int bubbleAnimTick = 0, bubbleSpeed = 7;

        // ===== 리소스 =====
        // P1 이미지
        Image imgP1_R_Idle, imgP1_R_Shoot, imgP1_L_Idle, imgP1_L_Shoot, imgP1_Stun;
        // P2 이미지(색상만 다른 세트)
        Image imgP2_R_Idle, imgP2_R_Shoot, imgP2_L_Idle, imgP2_L_Shoot, imgP2_Stun;

        // 공/적 이미지
        Image imgBubble1, imgBubble2, imgBubble3;
        Image imgEnemyR1, imgEnemyR2, imgEnemyL1, imgEnemyL2;
        Image imgEnemyTrapped, imgEnemyStun, imgFruit;

        readonly Random rng = new Random();

        // ====== 드롭 웨이브 스폰 필드 ======
        readonly Timer dropTimer = new Timer(); // 중앙 상단에서 적을 한 마리씩 떨어뜨리는 타이머
        int dropWaveCount = 0;                  // 총 스폰해야 할 적 수
        int dropSpawned = 0;                    // 이미 스폰된 수
        int dropIntervalMs = 180;               // 스폰 간격(ms)
        int dropSpreadX = 120;                  // 중앙 기준 좌우 퍼짐 폭

        public GameScene()
        {
            InitializeComponent();

            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            UpdateStyles();

            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;

            Load += delegate { Focus(); };
            KeyDown += OnKeyDown;
            KeyUp += OnKeyUp;
            Resize += delegate { ReposHUD(); };

            LoadImages();
            InitHUD();

            gameTimer.Interval = 16;
            gameTimer.Tick += Loop;

            // 드롭 웨이브 타이머 초기화
            dropTimer.Interval = dropIntervalMs;
            dropTimer.Tick += (s, e) => SpawnOneEnemyFromTop();
        }

        protected override bool IsInputKey(Keys k)
        {
            // 1P: A(left) D(right) W(jump) Space(shoot)
            if (k == Keys.A || k == Keys.D || k == Keys.W || k == Keys.Space) return true;
            // 2P: ←→↑ , NumPad0(shoot)
            if (k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.NumPad0) return true;
            return base.IsInputKey(k);
        }

        // ===== 외부 API =====
        public void Start(int seconds = 30)
        {
            stageSeconds = seconds;
            stageSw.Restart();
            gameEnded = false; timeUp = false;
            gameTimer.Start();
            Focus();
        }

        public void Stop()
        {
            gameTimer.Stop();
            stageSw.Stop();
            // 드롭 타이머도 정지
            dropTimer.Stop();
        }

        public void LoadStageFromLayout(Control layout, int enemyCount, int seconds)
        {
            ClearStage();

            var bg = layout.Controls.OfType<PictureBox>().FirstOrDefault(p => p.Dock == DockStyle.Fill && (p.Tag as string) != "platform");
            if (bg != null) { BackgroundImage = bg.Image; BackgroundImageLayout = ImageLayout.Stretch; }

            float sx = layout.Width > 0 ? (float)ClientSize.Width / layout.Width : 1f;
            float sy = layout.Height > 0 ? (float)ClientSize.Height / layout.Height : 1f;
            Rectangle Sc(Rectangle r) { return new Rectangle((int)Math.Round(r.Left * sx), (int)Math.Round(r.Top * sy), (int)Math.Round(r.Width * sx), (int)Math.Round(r.Height * sy)); }
            Point Sp(Point p) { return new Point((int)Math.Round(p.X * sx), (int)Math.Round(p.Y * sy)); }

            // 플랫폼 생성
            foreach (Control c in layout.Controls)
            {
                var pb = c as PictureBox; if (pb == null) continue;
                if ((pb.Tag as string) == "platform")
                {
                    var rr = Sc(pb.Bounds);
                    CreatePlatform(rr.Left, rr.Top, rr.Width, rr.Height, pb.BackgroundImage);
                }
            }

            // 플레이어 시작/리스폰 위치를 "좌우 하단 발판 위"로 정렬
            PositionPlayersOnBottomPlatforms();

            // 적은 즉시 배치하지 않고 "드롭 웨이브"로 스폰
            var enemyMarkers = layout.Controls.OfType<PictureBox>()
                                .Where(p => (p.Tag as string) == "enemy")
                                .Select(p => Sp(p.Location)).ToList();

            dropWaveCount = (enemyMarkers.Count > 0) ? enemyMarkers.Count : Math.Max(1, enemyCount);
            dropSpawned = 0;
            dropTimer.Interval = dropIntervalMs;
            dropTimer.Start();

            stageSeconds = seconds;
            stageSw.Reset();
            lblTimer.Text = "TIME " + FmtTime(stageSeconds);
            lblScore.Text = "SCORE " + score.ToString("D6");
            UpdateLivesHUD();
            ReposHUD();
            Start(stageSeconds);
        }

        public void ClearStage()
        {
            Stop();
            timeUp = false; gameEnded = false;
            p1Respawn = p2Respawn = false; p1Invuln = p2Invuln = false; p1InvulnMs = p2InvulnMs = 0;
            p1Left = p1Right = p2Left = p2Right = false; p1ShootCd = p1ShootTicks = p2ShootCd = p2ShootTicks = 0;

            BackgroundImage = null; BackgroundImageLayout = ImageLayout.None;

            for (int i = bubbles.Count - 1; i >= 0; i--) { if (bubbles[i].pb != null) Controls.Remove(bubbles[i].pb); }
            bubbles.Clear();
            for (int i = enemies.Count - 1; i >= 0; i--) { if (enemies[i].pb != null) { Controls.Remove(enemies[i].pb); enemies[i].pb.Dispose(); } }
            enemies.Clear();
            foreach (var plat in GetPlatforms().ToList()) { Controls.Remove(plat); plat.Dispose(); }

            if (p1 == null)
            {
                p1 = new PictureBox { Size = new Size(40, 40), BackColor = Color.Black, SizeMode = PictureBoxSizeMode.StretchImage, Image = imgP1_R_Idle };
                Controls.Add(p1); p1.BringToFront();
            }
            if (p2 == null)
            {
                p2 = new PictureBox { Size = new Size(40, 40), BackColor = Color.Black, SizeMode = PictureBoxSizeMode.StretchImage, Image = imgP2_L_Idle };
                Controls.Add(p2); p2.BringToFront();
            }
            p1.Left = p1.Top = -1000; p2.Left = p2.Top = -1000;

            // 드롭 웨이브 상태 리셋
            dropTimer.Stop();
            dropWaveCount = 0;
            dropSpawned = 0;
        }

        // ===== 입력 =====
        void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (gameEnded) return;

            // 1P: A(left) D(right) W(jump) Space(shoot)
            if (e.KeyCode == Keys.A) p1Left = true;
            if (e.KeyCode == Keys.D) p1Right = true;
            if (e.KeyCode == Keys.W && p1OnGround && !p1Respawn) { p1Vy = -p1Jump; p1OnGround = false; }
            if (e.KeyCode == Keys.Space) TryShoot(1);

            if (!IsCoop2P) return;

            // 2P: Left,Right,Up, NumPad0(shoot)
            if (e.KeyCode == Keys.Left) p2Left = true;
            if (e.KeyCode == Keys.Right) p2Right = true;
            if (e.KeyCode == Keys.Up && p2OnGround && !p2Respawn) { p2Vy = -p2Jump; p2OnGround = false; }
            if (e.KeyCode == Keys.NumPad0) TryShoot(2);
        }

        void OnKeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.A) p1Left = false;
            if (e.KeyCode == Keys.D) p1Right = false;

            if (!IsCoop2P) return;
            if (e.KeyCode == Keys.Left) p2Left = false;
            if (e.KeyCode == Keys.Right) p2Right = false;
        }

        // ===== 메인 루프 =====
        void Loop(object sender, EventArgs e)
        {
            // 리스폰/무적 처리
            HandleRespawnAndInvuln(ref p1Respawn, ref p1RespawnMs, ref p1Invuln, ref p1InvulnMs, p1, p1RespawnPoint, ref p1Vy, ref p1OnGround, p1Facing, true);
            if (IsCoop2P) HandleRespawnAndInvuln(ref p2Respawn, ref p2RespawnMs, ref p2Invuln, ref p2InvulnMs, p2, p2RespawnPoint, ref p2Vy, ref p2OnGround, p2Facing, false);

            if (gameEnded) { EndOfFrame(); return; }

            // 플레이어 이동/중력(1P): 기절 중이면 이미지 덮어쓰지 않음
            if (!p1Respawn)
            {
                UpdatePlayerMovement(p1, ref p1Vy, p1Gravity, p1Left, p1Right, p1Speed, ref p1OnGround, ref p1Facing, ref prevLeft, ref prevTop);
                if (p1ShootTicks > 0) { p1ShootTicks--; p1.Image = (p1Facing == 1) ? imgP1_R_Shoot : imgP1_L_Shoot; }
                else p1.Image = (p1Facing == 1) ? imgP1_R_Idle : imgP1_L_Idle;
            }

            // 플레이어 이동/중력(2P): 기절 중이면 이미지 덮어쓰지 않음
            if (IsCoop2P && !p2Respawn)
            {
                int prevL2 = p2.Left, prevT2 = p2.Top;
                UpdatePlayerMovement(p2, ref p2Vy, p2Gravity, p2Left, p2Right, p2Speed, ref p2OnGround, ref p2Facing, ref prevL2, ref prevT2);
                if (p2ShootTicks > 0) { p2ShootTicks--; p2.Image = (p2Facing == 1) ? imgP2_R_Shoot : imgP2_L_Shoot; }
                else p2.Image = (p2Facing == 1) ? imgP2_R_Idle : imgP2_L_Idle;
            }

            // 적 업데이트
            UpdateEnemies();

            // 충돌: 플레이어-적
            if (!p1Respawn && !p1Invuln && CollideWithAliveEnemy(p1)) OnPlayerHit(1);
            if (IsCoop2P && !p2Respawn && !p2Invuln && CollideWithAliveEnemy(p2)) OnPlayerHit(2);

            // 버블 업데이트
            UpdateBubbles();

            // 콤보/승패/HUD
            TickCombo();
            CheckWinCondition();
            EndOfFrame();
        }

        void UpdatePlayerMovement(PictureBox p, ref int vy, int gravity, bool left, bool right, int spd, ref bool onGround, ref int facing, ref int prevL, ref int prevT)
        {
            prevL = p.Left; prevT = p.Top;

            int dx = 0; if (left) dx -= spd; if (right) dx += spd;
            if (dx > 0) facing = 1; else if (dx < 0) facing = -1;

            int nextL = Math.Max(0, Math.Min(ClientSize.Width - p.Width, p.Left + dx));
            p.Left = nextL;

            p.Top += vy; vy += gravity;
            bool grounded = false;

            if (p.Bottom >= ClientSize.Height) { p.Top = ClientSize.Height - p.Height; vy = 0; grounded = true; }

            foreach (var plat in GetPlatforms())
            {
                if (p.Bounds.IntersectsWith(plat.Bounds))
                {
                    Rectangle now = p.Bounds; Rectangle plf = plat.Bounds;
                    int prevBottom = prevT + p.Height;
                    bool landing = (vy >= 0) && (prevBottom <= plf.Top) && (now.Bottom >= plf.Top) &&
                                   (now.Right > plf.Left + 4) && (now.Left < plf.Right - 4);
                    if (landing) { p.Top = plf.Top - p.Height; vy = 0; grounded = true; }
                }
            }
            onGround = grounded;
        }

        bool CollideWithAliveEnemy(PictureBox p)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i]; if (e.st != EnemyState.Normal) continue;
                if (p.Bounds.IntersectsWith(e.pb.Bounds)) return true;
            }
            return false;
        }

        void OnPlayerHit(int who)
        {
            const int StunDuration = 3000; // 기절 시간 3초

            if (who == 1)
            {
                p1Lives--; UpdateLivesHUD();
                p1.Image = imgP1_Stun; p1Respawn = true; p1RespawnMs = StunDuration; p1Invuln = false; p1InvulnMs = 0;
                p1Left = p1Right = false; p1Vy = 0; ResetCombo();
            }
            else
            {
                p2Lives--; UpdateLivesHUD();
                p2.Image = imgP2_Stun; p2Respawn = true; p2RespawnMs = StunDuration; p2Invuln = false; p2InvulnMs = 0;
                p2Left = p2Right = false; p2Vy = 0; ResetCombo();
            }

            // 패배 조건: 싱글은 1P 생명 0, 멀티는 둘 다 0일 때
            if ((!IsCoop2P && p1Lives <= 0) || (IsCoop2P && p1Lives <= 0 && p2Lives <= 0)) GameEnd(false);
        }

        void HandleRespawnAndInvuln(ref bool resp, ref int respMs, ref bool inv, ref int invMs, PictureBox p, Point respPt, ref int vy, ref bool onGround, int facing, bool isP1)
        {
            if (resp)
            {
                respMs -= gameTimer.Interval;
                Blink(p);
                if (respMs <= 0)
                {
                    p.Left = respPt.X; p.Top = respPt.Y; // 앵커 TopLeft 좌표
                    vy = 0; onGround = false;
                    if (isP1) p.Image = (facing == 1) ? imgP1_R_Idle : imgP1_L_Idle;
                    else p.Image = (facing == 1) ? imgP2_R_Idle : imgP2_L_Idle;
                    resp = false;
                    inv = true; invMs = 2000; p.Visible = true;
                }
            }
            else if (inv)
            {
                invMs -= gameTimer.Interval;
                Blink(p);
                if (invMs <= 0) { inv = false; p.Visible = true; }
            }
        }

        void Blink(PictureBox p) { bool blink = ((Environment.TickCount / 100) % 2) == 0; p.Visible = blink; }

        void TryShoot(int who)
        {
            if (who == 1)
            {
                if (p1Respawn || p1ShootCd > 0) return;
                p1ShootCd = 10; p1ShootTicks = 6;
                CreateBubble(p1, p1Facing, 1);
            }
            else
            {
                if (!IsCoop2P || p2Respawn || p2ShootCd > 0) return;
                p2ShootCd = 10; p2ShootTicks = 6;
                CreateBubble(p2, p2Facing, 2);
            }
        }

        void CreateBubble(PictureBox owner, int facing, int who)
        {
            var pb = new PictureBox
            {
                Size = new Size(18, 18),
                BackColor = Color.Black,
                SizeMode = PictureBoxSizeMode.StretchImage,
                Image = imgBubble1,
                Left = owner.Left + (facing == 1 ? owner.Width - 6 : -12),
                Top = owner.Top + owner.Height / 3,
                Tag = "bubble"
            };
            Controls.Add(pb); pb.BringToFront();
            bubbles.Add(new Bubble { pb = pb, dir = facing, life = BubbleLife, owner = who });
        }

        void UpdateBubbles()
        {
            bubbleAnimTick++;
            bool big = (bubbleAnimTick / 10) % 2 == 1;
            for (int i = bubbles.Count - 1; i >= 0; i--)
            {
                var b = bubbles[i]; if (b.pb == null) { bubbles.RemoveAt(i); continue; }

                b.life--;
                if (b.life <= 0) { b.pb.Image = imgBubble3; Controls.Remove(b.pb); b.pb.Dispose(); bubbles.RemoveAt(i); continue; }

                if (b.pb != null && b.pb.Tag as string == "bubble") b.pb.Image = big ? imgBubble2 : imgBubble1;

                b.pb.Left += b.dir * bubbleSpeed;
                if (b.pb.Right < 0 || b.pb.Left > ClientSize.Width)
                {
                    Controls.Remove(b.pb); b.pb.Dispose(); bubbles.RemoveAt(i); continue;
                }

                bool hit = false;
                for (int ei = 0; ei < enemies.Count; ei++)
                {
                    var e = enemies[ei]; if (e.st != EnemyState.Normal) continue;
                    if (b.pb.Bounds.IntersectsWith(e.pb.Bounds))
                    {
                        Controls.Remove(b.pb); b.pb.Dispose(); bubbles.RemoveAt(i); hit = true;
                        e.st = EnemyState.Trapped; e.stTicks = TrappedDur; e.dir = 0; e.vy = 0; e.onGround = false; e.pb.Image = imgEnemyTrapped;
                        IncreaseCombo(new Point(e.pb.Left + e.pb.Width / 2, e.pb.Top + e.pb.Height / 2));
                        break;
                    }
                }
                if (hit) continue;
            }

            if (p1ShootCd > 0) p1ShootCd--;
            if (p2ShootCd > 0) p2ShootCd--;
        }

        void UpdateEnemies()
        {
            int t = Environment.TickCount / 150;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                var e = enemies[i]; var epb = e.pb; if (epb == null) { enemies.RemoveAt(i); continue; }

                switch (e.st)
                {
                    case EnemyState.Normal:
                        e.aiTicks--;
                        if (e.aiTicks <= 0)
                        {
                            e.aiTicks = rng.Next(50, 120);
                            if (rng.Next(100) < 50) e.dir *= -1;
                            if (e.onGround && rng.Next(100) < 50) { e.vy = -17; e.onGround = false; }
                        }

                        epb.Left += e.dir * e.baseSpd;
                        if (epb.Left <= 0) { epb.Left = 0; e.dir = 1; }
                        if (epb.Right >= ClientSize.Width) { epb.Left = ClientSize.Width - epb.Width; e.dir = -1; }

                        epb.Top += e.vy; e.vy += 1;
                        if (epb.Bottom >= ClientSize.Height) { epb.Top = ClientSize.Height - epb.Height; e.vy = 0; e.onGround = true; }

                        foreach (var plat in GetPlatforms())
                        {
                            if (epb.Bounds.IntersectsWith(plat.Bounds))
                            {
                                Rectangle now = epb.Bounds; Rectangle plf = plat.Bounds;
                                int prevEnemyBottom = (epb.Top - e.vy) + epb.Height;
                                bool landing = (e.vy >= 0) && (prevEnemyBottom <= plf.Top) && (now.Bottom >= plf.Top) &&
                                               (now.Right > plf.Left + 4) && (now.Left < plf.Right - 4);
                                if (landing) { epb.Top = plf.Top - epb.Height; e.vy = 0; e.onGround = true; }
                            }
                        }

                        bool frame = (t % 2) == 0;
                        epb.Image = (e.dir >= 0) ? (frame ? imgEnemyR1 : imgEnemyR2)
                                                  : (frame ? imgEnemyL1 : imgEnemyL2);
                        break;

                    case EnemyState.Trapped:
                        epb.Top += TrappedUp;
                        e.vy = 0; e.onGround = false; epb.Image = imgEnemyTrapped;

                        if (p1.Bounds.IntersectsWith(epb.Bounds) || (IsCoop2P && p2.Bounds.IntersectsWith(epb.Bounds)))
                        { e.st = EnemyState.Fruit; epb.Image = imgFruit; e.vy = 0; e.onGround = false; break; }

                        e.stTicks--;
                        if (e.stTicks <= 0) { e.st = EnemyState.Fruit; epb.Image = imgFruit; e.vy = 0; e.onGround = false; }
                        break;

                    case EnemyState.Fruit:
                        epb.Top += e.vy; e.vy += 1;

                        if (epb.Bottom >= ClientSize.Height) { epb.Top = ClientSize.Height - epb.Height; e.vy = 0; e.onGround = true; }

                        foreach (var plat in GetPlatforms())
                        {
                            if (epb.Bounds.IntersectsWith(plat.Bounds))
                            {
                                Rectangle now = epb.Bounds; Rectangle plf = plat.Bounds;
                                int prevEnemyBottom = (epb.Top - e.vy) + epb.Height;
                                bool landing = (e.vy >= 0) && (prevEnemyBottom <= plf.Top) && (now.Bottom >= plf.Top) &&
                                               (now.Right > plf.Left + 4) && (now.Left < plf.Right - 4);
                                if (landing) { epb.Top = plf.Top - epb.Height; e.vy = 0; e.onGround = true; }
                            }
                        }

                        if (p1.Bounds.IntersectsWith(epb.Bounds) || (IsCoop2P && p2.Bounds.IntersectsWith(epb.Bounds)))
                        {
                            var mid = new Point(epb.Left + epb.Width / 2, epb.Top + epb.Height / 2);
                            AwardPoints(100, mid); IncreaseCombo(mid);

                            Controls.Remove(epb); epb.Dispose(); enemies.RemoveAt(i); continue;
                        }
                        break;
                }
            }
        }

        // ===== HUD/콤보 =====
        void InitHUD()
        {
            lblScore = new Label { AutoSize = true, Font = new Font("Segoe UI", 18f, FontStyle.Bold), ForeColor = Color.Yellow, BackColor = Color.Black, Text = "SCORE 000000", Left = 0, Top = 2 };
            Controls.Add(lblScore); lblScore.BringToFront();

            lblCombo = new Label { AutoSize = true, Font = new Font("Segoe UI", 14f, FontStyle.Bold), ForeColor = Color.Red, BackColor = Color.Black, Text = "COMBO x1.0", Left = 0, Top = lblScore.Bottom + 6 };
            Controls.Add(lblCombo); lblCombo.BringToFront();

            comboBg = new Panel { Left = 5, Top = lblCombo.Bottom + 4, Width = 160, Height = 8, BackColor = Color.FromArgb(60, 60, 60) };
            comboFill = new Panel { Left = 5, Top = lblCombo.Bottom + 4, Width = 0, Height = 8, BackColor = Color.Red };
            Controls.Add(comboBg); Controls.Add(comboFill); comboBg.BringToFront(); comboFill.BringToFront();

            lblTimer = new Label { AutoSize = true, Font = new Font("Segoe UI", 18f, FontStyle.Bold), ForeColor = Color.Cyan, BackColor = Color.Black, Text = "TIME 00:30" };
            Controls.Add(lblTimer); lblTimer.BringToFront();

            lblLives1 = new Label { AutoSize = true, Font = new Font("Segoe UI", 18f, FontStyle.Bold), ForeColor = Color.LawnGreen, BackColor = Color.Black, Text = "P1 x3" };
            Controls.Add(lblLives1); lblLives1.BringToFront();

            lblLives2 = new Label { AutoSize = true, Font = new Font("Segoe UI", 18f, FontStyle.Bold), ForeColor = Color.DeepSkyBlue, BackColor = Color.Black, Text = "P2 x3" };
            Controls.Add(lblLives2); lblLives2.BringToFront();

            ReposHUD();
        }

        void ReposHUD()
        {
            if (lblTimer != null) { lblTimer.Left = Math.Max(0, ClientSize.Width - lblTimer.Width - 8); lblTimer.Top = 2; }
            if (lblLives1 != null && lblTimer != null) { lblLives1.Left = Math.Max(0, ClientSize.Width - lblLives1.Width - 8); lblLives1.Top = lblTimer.Bottom + 6; }
            if (lblLives2 != null && lblLives1 != null) { lblLives2.Left = Math.Max(0, ClientSize.Width - lblLives2.Width - 8); lblLives2.Top = lblLives1.Bottom + 6; }
        }

        void UpdateLivesHUD()
        {
            if (lblLives1 != null) lblLives1.Text = "P1 x" + Math.Max(p1Lives, 0);
            if (lblLives2 != null) lblLives2.Text = "P2 x" + Math.Max(p2Lives, 0);
            ReposHUD();
        }

        string FmtTime(int sec) { if (sec < 0) sec = 0; int m = sec / 60; int s = sec % 60; return string.Format("{0:00}:{1:00}", m, s); }

        void UpdateScore(int add) { score += add; if (score < 0) score = 0; lblScore.Text = "SCORE " + score.ToString("D6"); }
        void AwardPoints(int basePts, Point center)
        {
            int pts = (int)Math.Round(basePts * comboMul);
            UpdateScore(pts);
            ShowFloat("+" + pts + " (x" + comboMul.ToString("0.0") + ")", center);
        }

        void ResetCombo() { comboMul = 1.0f; comboTicks = 0; UpdateComboHud(); }

        void IncreaseCombo(Point pos) { comboTicks = ComboWindowTicks; comboMul = Math.Min(ComboMax, (float)Math.Round(comboMul + ComboStep, 2)); UpdateComboHud(); ShowFloat("+x" + comboMul.ToString("0.0"), pos); }

        void TickCombo() { if (comboTicks > 0) { comboTicks--; if (comboTicks == 0 && comboMul > 1.0f) ResetCombo(); else UpdateComboHud(); } }

        void UpdateComboHud()
        {
            lblCombo.Text = string.Format("COMBO x{0:0.0}", comboMul);
            int maxW = comboBg.Width; int w = (comboTicks > 0) ? (int)(maxW * (comboTicks / (float)ComboWindowTicks)) : 0;
            comboFill.Width = Math.Max(0, Math.Min(maxW, w));
        }

        class FloatText { public Label lbl; public int life; public int dy; public int alpha; }
        readonly List<FloatText> floatTexts = new List<FloatText>();

        void ShowFloat(string text, Point center)
        {
            var lbl = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(255, Color.Gold),
                BackColor = Color.Black,
                Text = text
            };
            Controls.Add(lbl); lbl.BringToFront();
            lbl.Left = center.X - lbl.Width / 2; lbl.Top = center.Y - lbl.Height / 2;
            floatTexts.Add(new FloatText { lbl = lbl, life = 45, dy = -2, alpha = 255 });
        }

        void UpdateFloatTexts()
        {
            for (int i = floatTexts.Count - 1; i >= 0; i--)
            {
                var ft = floatTexts[i];
                ft.life--;
                ft.alpha = Math.Max(0, ft.alpha - 6);
                ft.lbl.Top += ft.dy;
                ft.lbl.ForeColor = Color.FromArgb(ft.alpha, ft.lbl.ForeColor.R, ft.lbl.ForeColor.G, ft.lbl.ForeColor.B);
                if (ft.life <= 0 || ft.alpha <= 0) { Controls.Remove(ft.lbl); ft.lbl.Dispose(); floatTexts.RemoveAt(i); }
            }
        }

        // ===== 승패/프레임마감 =====
        void CheckWinCondition()
        {
            if (gameEnded) return;

            // 모든 적을 다 떨어뜨렸고 + 현재 적이 0일 때만 클리어
            bool allSpawned = (dropSpawned >= dropWaveCount);
            if (allSpawned && enemies.Count == 0 && dropWaveCount > 0)
                GameEnd(true);
        }

        void EndOfFrame()
        {
            UpdateStageTimer();
            UpdateFloatTexts();
            ReposHUD();
        }

        void GameEnd(bool winFlag)
        {
            if (gameEnded) return;
            gameEnded = true;
            gameTimer.Stop(); stageSw.Stop();
            dropTimer.Stop(); // 드롭 타이머 정지
            ShowFloat(winFlag ? "YOU WIN!" : "YOU LOSE!", new Point(ClientSize.Width / 2, ClientSize.Height / 3));

            int elapsed = (int)stageSw.Elapsed.TotalSeconds;
            ResultReady?.Invoke(score, elapsed, winFlag);
            GameEnded?.Invoke(winFlag);
        }

        void UpdateStageTimer()
        {
            if (lblTimer == null || timeUp) return;
            int elapsed = (int)stageSw.Elapsed.TotalSeconds;
            int remain = Math.Max(0, stageSeconds - elapsed);
            lblTimer.Text = "TIME " + FmtTime(remain);

            if (remain <= 10)
            {
                bool blink = ((Environment.TickCount / 250) % 2) == 0;
                lblTimer.ForeColor = blink ? Color.Red : Color.Yellow;
            }
            else
            {
                lblTimer.ForeColor = Color.Cyan;
            }

            if (remain == 0) { timeUp = true; GameEnd(false); }
        }

        // ===== 스테이지/오브젝트 유틸 =====
        void CreatePlatform(int x, int y, int w, int h, Image bg)
        {
            PictureBox plat = new PictureBox(); plat.Left = x; plat.Top = y; plat.Width = w; plat.Height = h; plat.Tag = "platform";
            if (bg != null) { plat.BackColor = Color.Transparent; plat.BackgroundImage = bg; plat.BackgroundImageLayout = ImageLayout.Stretch; }
            else { plat.BackColor = Color.FromArgb(60, 60, 60); }
            Controls.Add(plat); plat.SendToBack();
        }

        IEnumerable<PictureBox> GetPlatforms() { return Controls.OfType<PictureBox>().Where(p => (p.Tag as string) == "platform"); }

        void SpawnEnemiesOnRandomPlatforms(int count)
        {
            var plats = GetPlatforms().ToList();
            if (plats.Count == 0)
            {
                for (int i = 0; i < count; i++) CreateEnemyAt(rng.Next(40, Math.Max(80, ClientSize.Width - 40)), 10, false);
                return;
            }
            for (int i = 0; i < count; i++)
            {
                var plat = plats[rng.Next(plats.Count)];
                int margin = 6;
                int minX = plat.Left + margin;
                int maxX = plat.Right - margin - 40;
                if (maxX < minX) maxX = minX;
                int x2 = rng.Next(minX, maxX + 1);
                int y2 = plat.Top - 40;
                CreateEnemyAt(x2, y2, true);
            }
        }

        void CreateEnemyAt(int x, int y, bool onGroundStart)
        {
            var epb = new PictureBox
            {
                Size = new Size(40, 40),
                BackColor = Color.Black,
                SizeMode = PictureBoxSizeMode.StretchImage,
                Left = x,
                Top = y,
                Image = (rng.Next(2) == 0) ? imgEnemyR1 : imgEnemyL1
            };
            Controls.Add(epb);
            epb.BringToFront();

            enemies.Add(new Enemy
            {
                pb = epb,
                dir = (rng.Next(2) == 0) ? 1 : -1,
                vy = 0,
                onGround = onGroundStart,
                st = EnemyState.Normal,
                stTicks = 0,
                baseSpd = rng.Next(1, 3),
                aiTicks = rng.Next(30, 100)
            });
        }

        // ===== 하단 발판 위 시작 배치 =====
        void PositionPlayersOnBottomPlatforms()
        {
            // 기본 여백 및 크기
            int marginX = 12;
            int w1 = p1?.Width ?? 40;
            int h1 = p1?.Height ?? 40;
            int w2 = p2?.Width ?? 40;
            int h2 = p2?.Height ?? 40;

            var plats = GetPlatforms().ToList();
            if (plats.Count == 0)
            {
                // 발판이 없다면 기존 바닥 시작으로 폴백
                p1RespawnPoint = new Point(marginX, Math.Max(0, ClientSize.Height - h1));
                p1.Left = p1RespawnPoint.X; p1.Top = p1RespawnPoint.Y; p1Vy = 0; p1OnGround = false; p1Facing = 1;

                if (IsCoop2P)
                {
                    int p2X = Math.Max(0, ClientSize.Width - marginX - w2);
                    int p2Y = Math.Max(0, ClientSize.Height - h2);
                    p2RespawnPoint = new Point(p2X, p2Y);
                    p2.Left = p2RespawnPoint.X; p2.Top = p2RespawnPoint.Y; p2Vy = 0; p2OnGround = false; p2Facing = -1;
                    p2.Visible = true; lblLives2.Visible = true;
                }
                else
                {
                    p2.Visible = false; lblLives2.Visible = false;
                }
                return;
            }

            int maxTop = plats.Max(pl => pl.Top);
            var bottomPlats = plats.Where(pl => pl.Top == maxTop).OrderBy(pl => pl.Left).ToList();

            Func<PictureBox, int, int, int> clampOnPlat = (plat, width, preferLeft) =>
            {
                int minX = plat.Left + marginX;
                int maxX2 = plat.Right - marginX - width;
                if (maxX2 < minX) maxX2 = minX;
                // preferLeft: 0 중간, 1 왼쪽 치우침, 2 오른쪽 치우침
                if (preferLeft == 1) return minX;
                if (preferLeft == 2) return maxX2;
                return (minX + maxX2) / 2;
            };

            // 왼쪽/오른쪽 하단 발판 선택
            PictureBox leftPlat = bottomPlats.First();
            PictureBox rightPlat = bottomPlats.Last();

            // P1: 왼쪽 하단 발판
            int p1X = clampOnPlat(leftPlat, w1, bottomPlats.Count == 1 ? 1 : 1);
            int p1Y = leftPlat.Top - h1;
            p1RespawnPoint = new Point(p1X, p1Y);
            p1.Left = p1RespawnPoint.X; p1.Top = p1RespawnPoint.Y; p1Vy = 0; p1OnGround = false; p1Facing = 1;

            if (IsCoop2P)
            {
                // P2: 오른쪽 하단 발판
                int prefer = (bottomPlats.Count == 1) ? 2 : 2;
                int p2X = clampOnPlat(rightPlat, w2, prefer);
                int p2Y = rightPlat.Top - h2;
                p2RespawnPoint = new Point(p2X, p2Y);
                p2.Left = p2RespawnPoint.X; p2.Top = p2RespawnPoint.Y; p2Vy = 0; p2OnGround = false; p2Facing = -1;
                p2.Visible = true; lblLives2.Visible = true;
            }
            else
            {
                p2.Visible = false; lblLives2.Visible = false;
            }
        }

        // ===== 중앙 상단 드롭 =====
        void SpawnOneEnemyFromTop()
        {
            if (dropSpawned >= dropWaveCount)
            {
                dropTimer.Stop();
                return;
            }

            int centerX = ClientSize.Width / 2;
            int x = centerX + rng.Next(-dropSpreadX, dropSpreadX + 1);
            x = Math.Max(24, Math.Min(ClientSize.Width - 24, x));
            int y = -40; // 화면 위에서 떨어지기 시작
            CreateEnemyAt(x, y, false);

            dropSpawned++;
        }

        // ===== 리소스 로드 =====
        void LoadImages()
        {
            // 버블/적
            imgBubble1 = SafeLoad("방울1.png");
            imgBubble2 = SafeLoad("방울2.png");
            imgBubble3 = SafeLoad("방울3.png");
            imgEnemyR1 = SafeLoad("적1.png");
            imgEnemyR2 = SafeLoad("적2.png");
            imgEnemyL1 = SafeLoad("적3.png");
            imgEnemyL2 = SafeLoad("적4.png");
            imgEnemyTrapped = SafeLoad("적소멸1.png");
            imgEnemyStun = SafeLoad("적소멸2.png");
            imgFruit = SafeLoad("적소멸3.png");

            // P1 
            imgP1_R_Idle = SafeLoad("주인공1.png");
            imgP1_R_Shoot = SafeLoad("주인공2.png");
            imgP1_L_Idle = SafeLoad("주인공3.png");
            imgP1_L_Shoot = SafeLoad("주인공4.png");
            imgP1_Stun = SafeLoad("주인공5.png");

            // P2 
            imgP2_R_Idle = SafeLoad("주인공1-1.png");
            imgP2_R_Shoot = SafeLoad("주인공2-2.png");
            imgP2_L_Idle = SafeLoad("주인공3-3.png");
            imgP2_L_Shoot = SafeLoad("주인공4-4.png");
            imgP2_Stun = SafeLoad("주인공5-5.png");
        }

        Image SafeLoad(string filename)
        {
            try { if (File.Exists(filename)) return Image.FromFile(filename); } catch { }
            var bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Magenta);
                using (var pen = new Pen(Color.Black, 2))
                    g.DrawRectangle(pen, 1, 1, 14, 14);
            }
            return bmp;
        }
    }
}
