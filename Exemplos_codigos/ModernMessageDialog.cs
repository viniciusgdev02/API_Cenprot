// ============================================================================
// Padrão: Diálogo customizado substituindo MessageBox
//
// Problema: MessageBox padrão do WinForms tem visual datado, não suporta
// cores contextuais, não permite copiar o conteúdo facilmente, e a área de
// texto é limitada. Em sistemas que mostram detalhes de erros longos ou
// resumos de operação, isso vira UX ruim.
//
// Solução: Form customizado com tipografia moderna, cor contextual baseada
// no tipo de mensagem, área de detalhes com scroll e botão "Copiar".
// ============================================================================

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Samples
{
    public enum TipoMensagem { Sucesso, Aviso, Erro, Info }

    public class ModernMessageDialog : Form
    {
        private readonly TipoMensagem _tipo;
        private readonly string _titulo;
        private readonly string _mensagem;
        private readonly string? _detalhes;

        // Paleta — cores neutras e profissionais
        private static readonly Color CorSucesso = Color.FromArgb(45, 140, 90);
        private static readonly Color CorAviso   = Color.FromArgb(200, 150, 40);
        private static readonly Color CorErro    = Color.FromArgb(190, 60, 70);
        private static readonly Color CorInfo    = Color.FromArgb(45, 85, 155);
        private static readonly Color CorTexto   = Color.FromArgb(40, 50, 65);
        private static readonly Color CorBorda   = Color.FromArgb(220, 225, 235);

        public ModernMessageDialog(
            TipoMensagem tipo,
            string titulo,
            string mensagem,
            string? detalhes = null)
        {
            _tipo = tipo;
            _titulo = titulo;
            _mensagem = mensagem;
            _detalhes = detalhes;
            MontarUI();
        }

        private void MontarUI()
        {
            this.Text = _titulo;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);
            this.Size = string.IsNullOrEmpty(_detalhes)
                ? new Size(480, 220)
                : new Size(540, 420);

            Color cor = ObterCor(_tipo);
            string icone = ObterIcone(_tipo);

            // Ícone circular no canto superior esquerdo
            var pnlIcone = new Panel
            {
                Location = new Point(25, 25),
                Size = new Size(50, 50),
                BackColor = Color.Transparent
            };
            pnlIcone.Paint += (s, e) => DesenharIcone(e.Graphics, cor, icone);

            // Título grande
            var lblTitulo = new Label
            {
                Text = _titulo,
                Location = new Point(90, 25),
                Size = new Size(this.ClientSize.Width - 110, 28),
                Font = new Font("Segoe UI", 13, FontStyle.Bold),
                ForeColor = cor
            };

            // Mensagem principal
            var lblMsg = new Label
            {
                Text = _mensagem,
                Location = new Point(90, 55),
                Size = new Size(this.ClientSize.Width - 110, 50),
                Font = new Font("Segoe UI", 10),
                ForeColor = CorTexto
            };

            // Área de detalhes (se houver)
            TextBox? txtDetalhes = null;
            if (!string.IsNullOrEmpty(_detalhes))
            {
                txtDetalhes = new TextBox
                {
                    Text = _detalhes,
                    Location = new Point(25, 120),
                    Size = new Size(this.ClientSize.Width - 50, 200),
                    Multiline = true,
                    ScrollBars = ScrollBars.Vertical,
                    ReadOnly = true,
                    Font = new Font("Consolas", 9),
                    BackColor = Color.FromArgb(248, 249, 251),
                    BorderStyle = BorderStyle.FixedSingle
                };
            }

            // Botões
            int yBotoes = this.ClientSize.Height - 55;

            var btnOk = new Button
            {
                Text = "OK",
                Location = new Point(this.ClientSize.Width - 115, yBotoes),
                Size = new Size(90, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = cor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.OK
            };
            btnOk.FlatAppearance.BorderSize = 0;

            this.Controls.AddRange(new Control[] { pnlIcone, lblTitulo, lblMsg, btnOk });

            if (txtDetalhes != null)
            {
                this.Controls.Add(txtDetalhes);

                var btnCopiar = new Button
                {
                    Text = "Copiar",
                    Location = new Point(25, yBotoes),
                    Size = new Size(90, 32),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(235, 237, 240),
                    ForeColor = CorTexto,
                    Font = new Font("Segoe UI", 9.5f),
                    Cursor = Cursors.Hand
                };
                btnCopiar.FlatAppearance.BorderSize = 0;
                btnCopiar.Click += (s, e) =>
                {
                    try
                    {
                        Clipboard.SetText($"{_titulo}\n\n{_mensagem}\n\n{_detalhes}");
                        btnCopiar.Text = "Copiado!";
                        var t = new Timer { Interval = 1500 };
                        t.Tick += (_, __) => { btnCopiar.Text = "Copiar"; t.Stop(); };
                        t.Start();
                    }
                    catch { /* clipboard pode falhar em RDP sem suporte */ }
                };
                this.Controls.Add(btnCopiar);
            }

            this.AcceptButton = btnOk;
            this.CancelButton = btnOk;
        }

        private static void DesenharIcone(Graphics g, Color cor, string icone)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using var brush = new SolidBrush(cor);
            g.FillEllipse(brush, 0, 0, 49, 49);

            using var font = new Font("Segoe UI", 22, FontStyle.Bold);
            using var brushTexto = new SolidBrush(Color.White);

            var sz = g.MeasureString(icone, font);
            g.DrawString(icone, font, brushTexto,
                (50 - sz.Width) / 2f,
                (50 - sz.Height) / 2f - 2);
        }

        private static Color ObterCor(TipoMensagem t) => t switch
        {
            TipoMensagem.Sucesso => CorSucesso,
            TipoMensagem.Aviso   => CorAviso,
            TipoMensagem.Erro    => CorErro,
            _                    => CorInfo
        };

        private static string ObterIcone(TipoMensagem t) => t switch
        {
            TipoMensagem.Sucesso => "✓",
            TipoMensagem.Aviso   => "!",
            TipoMensagem.Erro    => "✕",
            _                    => "i"
        };

        // ─────────────────────────────────────────────────────────────────
        // API estática estilo MessageBox.Show()
        // ─────────────────────────────────────────────────────────────────

        public static DialogResult Mostrar(
            IWin32Window? owner,
            TipoMensagem tipo,
            string titulo,
            string mensagem,
            string? detalhes = null)
        {
            using var dlg = new ModernMessageDialog(tipo, titulo, mensagem, detalhes);
            return dlg.ShowDialog(owner);
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // Exemplo de uso:
    // ─────────────────────────────────────────────────────────────────
    //
    // ModernMessageDialog.Mostrar(this, TipoMensagem.Sucesso,
    //     "Operação concluída",
    //     "Foram processados 1.234 registros com sucesso.");
    //
    // ModernMessageDialog.Mostrar(this, TipoMensagem.Erro,
    //     "Falha no processamento",
    //     "47 registros falharam. Veja os detalhes para análise.",
    //     resumoDeErrosFormatado);
    //
    // ─────────────────────────────────────────────────────────────────
}
