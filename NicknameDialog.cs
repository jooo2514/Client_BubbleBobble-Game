// ==========================================
// File: NicknameDialog.cs
// ==========================================
using System;
using System.Drawing;
using System.Windows.Forms;

namespace BubbleBobble
{
    public class NicknameDialog : Form
    {
        TextBox txt;
        Button btnOk, btnCancel;

        // 팔레트
        readonly Color ColBgDark = Color.Black;
        readonly Color ColField = Color.FromArgb(18, 18, 18);
        readonly Color ColLabel = Color.White;
        readonly Color ColOk = Color.LimeGreen;
        readonly Color ColCancel = Color.Crimson;
        public string Nickname { get { return txt.Text != null ? txt.Text.Trim() : string.Empty; } }

        public NicknameDialog()
        {
            // ----- 폼 기본 설정 -----
            Text = "닉네임 입력";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            ClientSize = new Size(340, 140);
            BackColor = ColBgDark;
            Font = new Font("Segoe UI", 10f, FontStyle.Regular);

            // ----- 라벨 -----
            var lbl = new Label
            {
                Left = 12,
                Top = 22,
                AutoSize = true,
                Text = "닉네임:",
                ForeColor = ColLabel,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            Controls.Add(lbl);

            // ----- 입력 필드 -----
            txt = new TextBox
            {
                Left = 78,
                Top = 18,
                Width = 240,
                MaxLength = 32,
                Text = "Player",
                BackColor = ColField,
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(txt);

            // ----- 버튼 -----
            btnOk = MakeBtn("확인", ColOk, 78, 70, DialogResult.OK);
            btnCancel = MakeBtn("취소", ColCancel, 180, 70, DialogResult.Cancel);

            // 확인 시 유효성 검사
            btnOk.Click += delegate (object s, EventArgs e)
            {
                if (!IsValidNickname(Nickname))
                {
                    MessageBox.Show(this,
                        "닉네임은 비어있을 수 없고, 한글/영문/숫자/공백/_- 만 사용할 수 있어요.",
                        "닉네임 확인", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    // DialogResult 적용 막기
                    this.DialogResult = DialogResult.None;
                    txt.Focus(); txt.SelectAll();
                }
            };

            Controls.Add(btnOk);
            Controls.Add(btnCancel);

            AcceptButton = btnOk;
            CancelButton = btnCancel;

            // 포커스 편의
            Shown += delegate { txt.SelectAll(); txt.Focus(); };
        }

        Button MakeBtn(string text, Color color, int left, int top, DialogResult result)
        {
            var b = new Button
            {
                Text = text,
                Left = left,
                Top = top,
                Width = 90,
                Height = 34,
                BackColor = color,
                ForeColor = Color.Black,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                DialogResult = result
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Shade(color, +0.12f);
            b.FlatAppearance.MouseDownBackColor = Shade(color, -0.15f);
            b.MouseEnter += delegate { b.BackColor = Shade(color, +0.12f); };
            b.MouseLeave += delegate { b.BackColor = color; };
            return b;
        }

        /// <summary>
        /// 닉네임 규칙: 공백 제외 1~32자, 허용 문자(한글/영문/숫자/공백/_-)
        /// </summary>
        bool IsValidNickname(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name.Length > 32) return false;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (char.IsLetterOrDigit(c)) continue;      // 영문/숫자/한글 포함
                if (c == '_' || c == '-' || c == ' ') continue;
                return false;
            }
            return true;
        }

        // 밝기 보정 (-1.0 ~ +1.0)
        Color Shade(Color c, float delta)
        {
            Func<int, int> Clamp = v => Math.Max(0, Math.Min(255, v));
            if (delta >= 0)
            {
                return Color.FromArgb(
                    Clamp(c.R + (int)((255 - c.R) * delta)),
                    Clamp(c.G + (int)((255 - c.G) * delta)),
                    Clamp(c.B + (int)((255 - c.B) * delta)));
            }
            else
            {
                float f = 1 + delta;
                return Color.FromArgb(
                    Clamp((int)(c.R * f)),
                    Clamp((int)(c.G * f)),
                    Clamp((int)(c.B * f)));
            }
        }
    }
}
