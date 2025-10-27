using System;
using System.Drawing;
using System.Windows.Forms;

namespace BubbleBobble
{
    partial class GameScene
    {
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 디자이너 Dispose — 여기서만 Dispose 정의.
        /// 게임 리소스 정리는 CleanupGameResources() 호출로 일원화.
        /// </summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                components?.Dispose();
                try { } catch { }
            }
            base.Dispose(disposing);
        }

        #region 디자이너 생성 코드
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.SuspendLayout();
            // 
            // GameScene
            // 
            this.AutoScaleMode = AutoScaleMode.None;
            this.BackColor = Color.Black;
            this.Name = "GameScene";
            this.Size = new Size(960, 540);
            this.ResumeLayout(false);
        }
        #endregion
    }
}
