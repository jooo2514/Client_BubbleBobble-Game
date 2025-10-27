// ==========================================
// File: MainForm.cs
// ==========================================
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BubbleBobble
{
    public class BubbleButton : Button
    {
        public int CornerRadius = 0; // 네모
        public Color BaseColor = Color.FromArgb(255, 255, 120);
        public Color HighlightColor = Color.FromArgb(255, 200, 80);
        public Color BorderColor = Color.FromArgb(60, 30, 0);

        bool _hover;
        bool _pressed;
        float _pulse;               // 0.0 ~ 1.0
        readonly Timer _anim = new Timer();

        public BubbleButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint, true);

            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            ForeColor = Color.Black;
            Font = new Font("Segoe UI", 14f, FontStyle.Bold);

            
            _anim.Interval = 16;
            _anim.Tick += delegate
            {
                if (_hover && _pulse < 1f) _pulse += 0.08f;
                else if (!_hover && _pulse > 0f) _pulse -= 0.08f;
                Invalidate();
            };
            _anim.Start();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; base.OnMouseUp(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            
            float glow = 0.12f * _pulse;
            Color c1 = Lerp(BaseColor, Color.White, 0.10f + glow);
            Color c2 = Lerp(HighlightColor, Color.White, 0.04f + glow);
            if (_pressed) { var t = c1; c1 = c2; c2 = t; }

            using (var gp = RoundRect(rect, CornerRadius))
            using (var br = new LinearGradientBrush(rect, c1, c2, LinearGradientMode.Vertical))
            {
                e.Graphics.FillPath(br, gp);
                using (var pen = new Pen(BorderColor, 2f))
                    e.Graphics.DrawPath(pen, gp);
            }

          
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using (var s2 = new SolidBrush(ForeColor))
                e.Graphics.DrawString(Text, Font, s2, rect, sf);
        }

        static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            if (radius <= 0) { var gp0 = new GraphicsPath(); gp0.AddRectangle(r); gp0.CloseFigure(); return gp0; }
            int d = radius * 2;
            var gp = new GraphicsPath();
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        static Color Lerp(Color a, Color b, float t)
        {
            if (t < 0) t = 0; if (t > 1) t = 1;
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }
    public class MainForm : Form
    {
        TextBox txtHost, txtPort;
        BubbleButton btnConnect, btnStart, btnRanking, btnExit;
        Label lblStatus, title;
        Panel connectPanel, buttonsPanel;

        NetClient net;
        int playerId;
        string nickname;

        public MainForm()
        {
            Text = "Bubble Bobble - Main";
            ClientSize = new Size(980, 560);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            BackColor = Color.Black;

            // Background image 
            try
            {
                if (System.IO.File.Exists("메인배경.png"))
                {
                    BackgroundImage = Image.FromFile("메인배경.png");
                    BackgroundImageLayout = ImageLayout.Stretch;
                }
            }
            catch { }

            // Title 
            title = new Label
            {
                AutoSize = false,
                Text = "BUBBLE  BOBBLE",
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 22, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            title.Paint += Title_Paint;
            Controls.Add(title);


            connectPanel = new Panel { BackColor = Color.FromArgb(120, 0, 0, 0) };
            connectPanel.Paint += Card_Paint;
            Controls.Add(connectPanel);

            var lblHost = MakeLabel("Host");
            var lblPort = MakeLabel("Port");
            txtHost = MakeTextBox("127.0.0.1", 140);
            txtPort = MakeTextBox("7777", 60);

            btnConnect = MakeButton("CONNECT", new Size(100, 36), Color.FromArgb(255, 230, 100), Color.FromArgb(255, 180, 40));
            btnConnect.Click += async (s, e) =>
            {
                btnConnect.Enabled = false;
                lblStatus.Text = "Connecting...";
                try
                {
                    net = new NetClient();
                    net.OnMessage += Net_OnMessage;
                    await net.ConnectAsync(txtHost.Text.Trim(), int.Parse(txtPort.Text.Trim()));
                    lblStatus.Text = "Connected. Waiting welcome...";
                }
                catch (Exception ex)
                {
                    lblStatus.Text = "Connect failed: " + ex.Message;
                    btnConnect.Enabled = true;
                }
            };
            connectPanel.Controls.AddRange(new Control[] { lblHost, txtHost, lblPort, txtPort, btnConnect });

            lblStatus = new Label
            {
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Color.Yellow,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Text = "Not connected"
            };
            Controls.Add(lblStatus);

            buttonsPanel = new Panel { BackColor = Color.Transparent };
            Controls.Add(buttonsPanel);

            btnStart = MakeButton("START GAME", new Size(240, 50), Color.FromArgb(140, 235, 120), Color.FromArgb(80, 205, 90));
            btnStart.Click += StartClicked;

            btnRanking = MakeButton("RANKING", new Size(240, 50), Color.FromArgb(120, 200, 255), Color.FromArgb(70, 150, 230));
            btnRanking.Click += async (s, e) =>
            {
                if (net == null || !net.IsConnected) { MessageBox.Show("서버에 먼저 연결하세요."); return; }
                await net.SendAsync(new { type = "get_ranking", top = 30 });
            };

            btnExit = MakeButton("EXIT", new Size(240, 50), Color.FromArgb(255, 140, 140), Color.FromArgb(235, 80, 80));
            btnExit.Click += (s, e) => Close();

            btnStart.Enabled = false;
            btnRanking.Enabled = false;
            buttonsPanel.Controls.AddRange(new Control[] { btnStart, btnRanking, btnExit });

            Resize += (s, e) => ApplyLayout();
            ApplyLayout();

            FormClosing += delegate { if (net != null) net.Dispose(); };
        }

        void ApplyLayout()
        {
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            int margin = 17;

            int titleW = Math.Min((int)(W * 0.55), 520);
            title.SetBounds(margin, margin, titleW, 48);

            int cpW = Math.Max(220, (int)(W * 0.23));
            int cpH = 96;
            connectPanel.SetBounds(W - cpW - margin, margin, cpW, cpH);

            int pad = 10;
            int y = pad;
            Control lblHost = connectPanel.Controls[0];
            Control tbHost = connectPanel.Controls[1];
            Control lblPort = connectPanel.Controls[2];
            Control tbPort = connectPanel.Controls[3];
            Control btnConn = connectPanel.Controls[4];

            int rowH = 22;
            lblHost.SetBounds(pad, y + 3, 40, rowH);
            tbHost.SetBounds(lblHost.Right, y, cpW - (lblHost.Right) - pad - 90 - 12, rowH + 4);
            lblPort.SetBounds(tbHost.Right + 8, y + 3, 30, rowH);
            tbPort.SetBounds(lblPort.Right + 3, y, 48, rowH + 4);
            btnConn.SetBounds(cpW - 100 - pad, cpH - 36 - pad, 100, 36);

            lblStatus.Left = connectPanel.Left + 4;
            lblStatus.Top = connectPanel.Bottom + 6;

            int bpW = 300;
            int bpH = 3 * 50 + 2 * 10;
            buttonsPanel.SetBounds((W - bpW) / 2, H - bpH - 24, bpW, bpH);

            int bx = (bpW - 240) / 2;
            btnStart.Location = new Point(bx, 0);
            btnRanking.Location = new Point(bx, 50 + 10);
            btnExit.Location = new Point(bx, 2 * (50 + 10));
        }

        Label MakeLabel(string text)
        {
            return new Label
            {
                AutoSize = true,
                Text = text,
                BackColor = Color.Transparent,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
        }

        TextBox MakeTextBox(string init, int width)
        {
            return new TextBox
            {
                Width = width,
                Text = init,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(20, 20, 20),
                ForeColor = Color.White
            };
        }

        BubbleButton MakeButton(string text, Size size, Color baseColor, Color hiColor)
        {
            return new BubbleButton
            {
                Text = text,
                Size = size,
                CornerRadius = 0,
                ForeColor = Color.Black,
                BaseColor = baseColor,
                HighlightColor = hiColor
            };
        }

        void Card_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = ((Control)sender).ClientRectangle;
            r.Inflate(-1, -1);

            using (var gp = new GraphicsPath())
            {
                int rad = 10; int d = rad * 2;
                gp.AddArc(r.X, r.Y, d, d, 180, 90);
                gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                gp.CloseFigure();

                using (var sb = new SolidBrush(Color.FromArgb(68, 0, 0, 0)))
                    e.Graphics.FillPath(sb, gp);
                using (var p = new Pen(Color.FromArgb(200, 255, 255, 255), 1.0f))
                    e.Graphics.DrawPath(p, gp);
            }
        }

        void Title_Paint(object sender, PaintEventArgs e)
        {
            var lbl = (Label)sender;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = new GraphicsPath())
            {
                path.AddString(lbl.Text, lbl.Font.FontFamily, (int)FontStyle.Bold,
                               e.Graphics.DpiY * lbl.Font.Size / 72f,
                               lbl.ClientRectangle,
                               new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center });

                using (var p1 = new Pen(Color.FromArgb(255, 255, 205, 60), 6.0f) { LineJoin = LineJoin.Round })
                    e.Graphics.DrawPath(p1, path);
                using (var p2 = new Pen(Color.FromArgb(255, 255, 150, 20), 3.0f) { LineJoin = LineJoin.Round })
                    e.Graphics.DrawPath(p2, path);
                using (var b = new SolidBrush(Color.FromArgb(255, 250, 250, 80)))
                    e.Graphics.FillPath(b, path);
            }
        }

        void UI(Action a) { if (IsDisposed) return; if (InvokeRequired) BeginInvoke(a); else a(); }

        async void Net_OnMessage(dynamic msg)
        {
            try
            {
                string type = msg.type != null ? (string)msg.type : string.Empty;
                switch (type)
                {
                    case "welcome":
                        UI(delegate { lblStatus.Text = "Connected. ID=" + (msg.id != null ? msg.id.ToString() : "?"); btnStart.Enabled = true; btnRanking.Enabled = true; });
                        break;

                    case "registered":
                        playerId = msg.playerId != null ? (int)msg.playerId : 0;
                        UI(delegate { lblStatus.Text = string.Format("Registered: {0} (ID={1})", nickname, playerId); });
                        await net.SendAsync(new { type = "start_game" });
                        break;

                    case "game_started":
                        UI(delegate
                        {
                            var g = new GameForm(net, GameMode.Single);
                            g.FormClosed += delegate { this.Show(); this.Activate(); };
                            this.Hide();
                            g.Show();
                            g.Activate();
                        });
                        break;

                    case "ranking":
                        UI(delegate { var r = new RankingForm(msg.items); r.ShowDialog(this); });
                        break;

                    case "error":
                        UI(delegate { MessageBox.Show((string)msg.message, "Server Error"); });
                        break;
                }
            }
            catch {  }
        }

        void StartClicked(object sender, EventArgs e)
        {
            using (var dlg = new ModeDialog())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                if (dlg.SelectedMode == GameMode.Single)
                {
                    if (net == null || !net.IsConnected) { MessageBox.Show("서버에 먼저 연결하세요."); return; }
                    using (var nd = new NicknameDialog())
                    {
                        if (nd.ShowDialog(this) != DialogResult.OK) return;
                        nickname = nd.Nickname != null ? nd.Nickname.Trim() : string.Empty;
                    }
                    if (string.IsNullOrEmpty(nickname)) { MessageBox.Show("닉네임을 입력하세요."); return; }
                    var _ = net.SendAsync(new { type = "register", nickname = nickname });
                }
                else
                {
                    var g = new GameForm(null, GameMode.Coop2P);
                    g.FormClosed += delegate { this.Show(); this.Activate(); };
                    this.Hide();
                    g.Show();
                    g.Activate();
                }
            }
        }

        class ModeDialog : Form
        {
            public GameMode SelectedMode { get; private set; }

            public ModeDialog()
            {
                Text = "Select Mode";
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false; MinimizeBox = false;
                ClientSize = new Size(420, 170);
                BackColor = Color.Black;
                DoubleBuffered = true;

                var cap = new Label
                {
                    Left = 20,
                    Top = 18,
                    Width = 380,
                    Height = 30,
                    Text = "게임 모드 선택",
                    BackColor = Color.Transparent,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 14, FontStyle.Bold)
                };
                Controls.Add(cap);

                var btnSingle = new BubbleButton
                {
                    Text = "싱글 플레이",
                    Left = 20,
                    Top = 70,
                    Size = new Size(170, 56),
                    BaseColor = Color.FromArgb(140, 235, 120),
                    HighlightColor = Color.FromArgb(80, 205, 90),
                    CornerRadius = 0
                };
                var btnCoop = new BubbleButton
                {
                    Text = "멀티플레이 (2P)",
                    Left = 220,
                    Top = 70,
                    Size = new Size(180, 56),
                    BaseColor = Color.FromArgb(120, 200, 255),
                    HighlightColor = Color.FromArgb(70, 150, 230),
                    CornerRadius = 0
                };

                btnSingle.Click += delegate { SelectedMode = GameMode.Single; DialogResult = DialogResult.OK; };
                btnCoop.Click += delegate { SelectedMode = GameMode.Coop2P; DialogResult = DialogResult.OK; };

                Controls.Add(btnSingle);
                Controls.Add(btnCoop);
            }
        }
    }

    public enum GameMode { Single = 0, Coop2P = 1 }
}
