// ==========================================
// File: RankingForm.cs
// ==========================================
using System;
using System.Drawing;
using System.Windows.Forms;

namespace BubbleBobble
{
    public class RankingForm : Form
    {
        public RankingForm(dynamic items)
        {
            Text = "랭킹";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(520, 420);
            BackColor = Color.Black;

            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.Black
            };
            Controls.Add(grid);

            grid.Columns.Add("nickname", "닉네임");
            grid.Columns.Add("score", "점수");
            grid.Columns.Add("seconds", "시간(초)");
            grid.Columns.Add("created", "기록 시각");

            foreach (var it in items)
            {
                grid.Rows.Add((string)it.nickname, (int)it.score, (int)it.seconds, (string)it.created_at);
            }
        }
    }
}
