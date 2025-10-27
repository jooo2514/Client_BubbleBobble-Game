// ==========================================
// File: GameForm.cs
// ==========================================
using System;
using System.Drawing;
using System.Windows.Forms;

namespace BubbleBobble
{
    public class GameForm : Form
    {
        private readonly NetClient _net;
        private readonly GameMode _mode;
        private GameScene scene;
        private Control[] stages;
        private int stageIndex = 0;
        private bool _scoreSentForThisStage = false;

        public GameForm(NetClient net, GameMode mode)
        {
            _net = net;
            _mode = mode;

            this.Text = mode == GameMode.Single ? "BubbleBobble - Single" : "BubbleBobble - 2P Coop";
            this.StartPosition = FormStartPosition.CenterScreen;
            this.AutoScaleMode = AutoScaleMode.None;
            this.ClientSize = new Size(900, 600);

            scene = new GameScene { Dock = DockStyle.Fill, IsCoop2P = (mode == GameMode.Coop2P) };
            this.Controls.Add(scene);

            scene.ResultReady += Scene_ResultReady;
            scene.GameEnded += Scene_GameEnded;

            stages = new Control[]
            {
                new Stage1Layout(),
                new Stage2Layout(),
                new Stage3Layout(),
            };

            this.Shown += delegate
            {
                this.BeginInvoke(new Action(delegate
                {
                    LoadStage(stageIndex);
                    scene.Focus();
                }));
            };
        }

        private void LoadStage(int idx)
        {
            _scoreSentForThisStage = false;

            int enemyCount = (idx == 0) ? 5 : 7;
            int seconds = (idx == 0) ? 30 : 45;

            if (_mode == GameMode.Coop2P)
            {
                enemyCount = (int)Math.Ceiling(enemyCount * 1.5);
                seconds += 10;
            }

            scene.LoadStageFromLayout(stages[idx], enemyCount, seconds);
        }

        private async void Scene_ResultReady(int score, int seconds, bool win)
        {
            if (_scoreSentForThisStage) return;
            _scoreSentForThisStage = true;

            if (_mode == GameMode.Single && _net != null && _net.IsConnected)
            {
                try { await _net.SendAsync(new { type = "submit_score", score = score, seconds = seconds }); }
                catch { }
            }
        }

        private void Scene_GameEnded(bool win)
        {
            if (win)
            {
                stageIndex++;
                if (stageIndex < stages.Length)
                {
                    LoadStage(stageIndex);
                    scene.Focus();
                }
                else
                {
                    MessageBox.Show("모든 스테이지 클리어! 🎉", "BubbleBobble");
                    this.Close();
                }
            }
            else
            {
                MessageBox.Show("You Lose!", "BubbleBobble");
                this.Close();
            }
        }
    }
}
