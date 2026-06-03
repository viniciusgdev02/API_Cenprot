// ============================================================================
// Padrão: Grid responsivo de cards em WinForms
//
// Problema: WinForms é da era pré-responsividade. Cards em posições fixas
// ficam ruins em resoluções diferentes (notebook vs monitor 4K, RDP, etc).
// FlowLayoutPanel/TableLayoutPanel funcionam mas com limitações visuais.
//
// Solução: Reorganização manual no evento Resize com cálculo de colunas
// baseado na largura disponível, mantendo espaçamento e proporções.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Samples
{
    /// <summary>
    /// Container de cards que se reorganizam em colunas conforme a largura.
    /// Cards são posicionados em grid uniforme, mantendo proporção.
    /// </summary>
    public class ResponsiveCardGrid : Panel
    {
        private readonly List<Control> _cards = new();
        private int _colunas = 2;
        private int _espacamento = 20;
        private int _larguraMinCard = 220;
        private int _alturaCard = 140;

        public int Espacamento
        {
            get => _espacamento;
            set { _espacamento = value; Reorganizar(); }
        }

        public int LarguraMinCard
        {
            get => _larguraMinCard;
            set { _larguraMinCard = value; Reorganizar(); }
        }

        public int AlturaCard
        {
            get => _alturaCard;
            set { _alturaCard = value; Reorganizar(); }
        }

        public ResponsiveCardGrid()
        {
            this.DoubleBuffered = true;
            this.Resize += (s, e) => Reorganizar();
        }

        public void AdicionarCard(Control card)
        {
            _cards.Add(card);
            this.Controls.Add(card);
            Reorganizar();
        }

        public void LimparCards()
        {
            foreach (var c in _cards)
                this.Controls.Remove(c);
            _cards.Clear();
        }

        /// <summary>
        /// Calcula o número ótimo de colunas baseado na largura disponível
        /// e reorganiza os cards num grid uniforme.
        /// </summary>
        private void Reorganizar()
        {
            if (_cards.Count == 0 || this.Width <= 0) return;

            int larguraDisponivel = this.Width - _espacamento * 2;

            // Determina quantas colunas cabem mantendo a largura mínima
            int colunasPossiveis = Math.Max(1,
                (larguraDisponivel + _espacamento) / (_larguraMinCard + _espacamento));

            _colunas = Math.Min(colunasPossiveis, _cards.Count);

            // Largura real do card = espaço dividido pelas colunas
            int larguraCard = (larguraDisponivel - _espacamento * (_colunas - 1)) / _colunas;

            this.SuspendLayout();

            for (int i = 0; i < _cards.Count; i++)
            {
                int col = i % _colunas;
                int linha = i / _colunas;

                int x = _espacamento + col * (larguraCard + _espacamento);
                int y = _espacamento + linha * (_alturaCard + _espacamento);

                _cards[i].Location = new Point(x, y);
                _cards[i].Size = new Size(larguraCard, _alturaCard);
            }

            this.ResumeLayout();
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // Exemplo de uso:
    // ─────────────────────────────────────────────────────────────────
    //
    // var grid = new ResponsiveCardGrid
    // {
    //     Dock = DockStyle.Fill,
    //     LarguraMinCard = 240,
    //     AlturaCard = 160
    // };
    //
    // grid.AdicionarCard(CriarCard("Anuências", "Consultar e baixar PDFs"));
    // grid.AdicionarCard(CriarCard("Certidões", "Vincular e enviar PDFs"));
    // grid.AdicionarCard(CriarCard("Cancelamentos", "Processar em lote"));
    // grid.AdicionarCard(CriarCard("Apontamentos", "Consultar por data"));
    //
    // form.Controls.Add(grid);
    //
    // // Resultado:
    // // Tela pequena (< 700px): 1 coluna empilhada
    // // Tela média (700-1000px): 2 colunas (2x2)
    // // Tela grande (> 1000px): 4 colunas (1 linha)
    //
    // ─────────────────────────────────────────────────────────────────
}
