using System;
using System.Collections.Generic;

namespace Rpg.Combat
{
    /// <summary>Direzioni del cursore: WASD e frecce mappano qui, il resto lo fa il core.</summary>
    public enum MenuDirection
    {
        Up,
        Down,
        Left,
        Right
    }

    /// <summary>
    /// Una casella del menu: cosa mostra e quale comando esegue quando la confermi.
    /// La casella non decide nulla: contiene solo l'azione gia' pronta.
    /// </summary>
    public sealed class MenuCell
    {
        /// <summary>Casella inutilizzabile (es. colonna in piu' in una riga piu' corta).</summary>
        public static readonly MenuCell Empty = new MenuCell(string.Empty, null);

        public string Label { get; private set; }
        public IBattleAction Action { get; private set; }

        public MenuCell(string label, IBattleAction action)
        {
            Label = label ?? string.Empty;
            Action = action;
        }

        public bool IsEmpty { get { return Action == null; } }
    }

    /// <summary>
    /// Griglia di scelte per il turno del giocatore: righe = voci (Attacca, Cura, Attendi),
    /// colonne = bersagli. Nessun riferimento a Unity: la UI legge solo indici ed etichette.
    /// Il cursore salta le caselle non eseguibili, cosi' non si puo' confermare qualcosa
    /// che il motore rifiuterebbe (e il turno non si perde).
    /// </summary>
    public sealed class UIGrid
    {
        private static readonly IReadOnlyList<MenuCell> NoCells = new List<MenuCell>();

        private readonly Combatant _actor;
        private readonly BattleContext _context;
        private readonly List<string> _rowLabels = new List<string>();
        private readonly List<List<MenuCell>> _rows = new List<List<MenuCell>>();

        public UIGrid(Combatant actor, BattleContext context)
        {
            if (actor == null) throw new ArgumentNullException("actor");
            if (context == null) throw new ArgumentNullException("context");
            _actor = actor;
            _context = context;
        }

        public Combatant Actor { get { return _actor; } }
        public int RowCount { get { return _rows.Count; } }

        public int ColumnCount
        {
            get
            {
                int max = 0;
                for (int i = 0; i < _rows.Count; i++)
                    if (_rows[i].Count > max) max = _rows[i].Count;
                return max;
            }
        }

        /// <summary>Riga selezionata (la voce di menu).</summary>
        public int RowIndex { get; private set; }

        /// <summary>Colonna selezionata (il bersaglio).</summary>
        public int ColumnIndex { get; private set; }

        public MenuCell Selected { get { return Cell(RowIndex, ColumnIndex); } }

        /// <summary>True solo se la casella scelta puo' essere eseguita adesso.</summary>
        public bool CanConfirm { get { return IsEnabled(RowIndex, ColumnIndex); } }

        public UIGrid AddRow(string label, params MenuCell[] cells)
        {
            return AddRow(label, (IList<MenuCell>)cells);
        }

        public UIGrid AddRow(string label, IList<MenuCell> cells)
        {
            List<MenuCell> row = new List<MenuCell>();
            if (cells != null) row.AddRange(cells);
            _rows.Add(row);
            _rowLabels.Add(label ?? string.Empty);
            return this;
        }

        public string RowLabel(int row)
        {
            return row >= 0 && row < _rowLabels.Count ? _rowLabels[row] : string.Empty;
        }

        public IReadOnlyList<MenuCell> RowCells(int row)
        {
            return row >= 0 && row < _rows.Count ? _rows[row] : NoCells;
        }

        public MenuCell Cell(int row, int column)
        {
            if (row < 0 || row >= _rows.Count) return MenuCell.Empty;
            List<MenuCell> cells = _rows[row];
            if (column < 0 || column >= cells.Count) return MenuCell.Empty;
            return cells[column];
        }

        /// <summary>La casella e' utilizzabile per l'attore corrente? (delegato a CanExecute)</summary>
        public bool IsEnabled(int row, int column)
        {
            MenuCell cell = Cell(row, column);
            return cell != null && cell.Action != null && cell.Action.CanExecute(_actor, _context);
        }

        /// <summary>Sposta il cursore, saltando righe/caselle non utilizzabili. True se si e' mosso.</summary>
        public bool Move(MenuDirection direction)
        {
            int previousRow = RowIndex;
            int previousColumn = ColumnIndex;

            switch (direction)
            {
                case MenuDirection.Up:
                    MoveVertical(-1);
                    break;
                case MenuDirection.Down:
                    MoveVertical(1);
                    break;
                case MenuDirection.Left:
                    MoveHorizontal(-1);
                    break;
                case MenuDirection.Right:
                    MoveHorizontal(1);
                    break;
            }

            return RowIndex != previousRow || ColumnIndex != previousColumn;
        }

        /// <summary>
        /// Conferma la casella scelta. False se non e' eseguibile: in quel caso il turno
        /// non va consumato, il giocatore resta sul menu.
        /// </summary>
        public bool TryConfirm(out IBattleAction action)
        {
            action = null;
            if (!CanConfirm) return false;
            action = Selected.Action;
            return true;
        }

        /// <summary>Porta il cursore sulla prima casella eseguibile (in alto a sinistra).</summary>
        public void SelectFirstEnabled()
        {
            for (int row = 0; row < _rows.Count; row++)
            {
                if (!RowHasEnabled(row)) continue;
                RowIndex = row;
                ColumnIndex = NearestEnabledColumn(row, 0);
                return;
            }

            RowIndex = 0;
            ColumnIndex = 0;
        }

        private void MoveVertical(int step)
        {
            for (int row = RowIndex + step; row >= 0 && row < _rows.Count; row += step)
            {
                if (!RowHasEnabled(row)) continue;
                RowIndex = row;
                ColumnIndex = NearestEnabledColumn(row, ColumnIndex);
                return;
            }
        }

        private void MoveHorizontal(int step)
        {
            int limit = CellCount(RowIndex);
            for (int column = ColumnIndex + step; column >= 0 && column < limit; column += step)
            {
                if (!IsEnabled(RowIndex, column)) continue;
                ColumnIndex = column;
                return;
            }
        }

        private int CellCount(int row)
        {
            return row >= 0 && row < _rows.Count ? _rows[row].Count : 0;
        }

        private bool RowHasEnabled(int row)
        {
            int count = CellCount(row);
            for (int column = 0; column < count; column++)
                if (IsEnabled(row, column)) return true;
            return false;
        }

        /// <summary>Prima la colonna preferita, poi a sinistra, poi a destra.</summary>
        private int NearestEnabledColumn(int row, int preferred)
        {
            int count = CellCount(row);
            int start = preferred;
            if (start > count - 1) start = count - 1;

            for (int column = start; column >= 0; column--)
                if (IsEnabled(row, column)) return column;

            for (int column = start + 1; column < count; column++)
                if (IsEnabled(row, column)) return column;

            return 0;
        }

        /// <summary>
        /// Menu standard del turno: una riga per mossa (una casella per nemico vivo),
        /// Cura (per alleato vivo) e Attendi. healAmount = 0 nasconde la riga Cura.
        /// </summary>
        public static UIGrid BuildTurnMenu(Combatant actor, BattleContext context, int healAmount = 20)
        {
            UIGrid grid = new UIGrid(actor, context);

            List<Combatant> enemies = context.AliveEnemiesOf(actor);
            IReadOnlyList<MoveDefinition> moves = actor.Moves;
            for (int m = 0; m < moves.Count; m++)
            {
                MoveDefinition move = moves[m];
                List<Combatant> targets = move.TargetTeam == MoveTargetTeam.Ally
                    ? context.AliveAlliesOf(actor)
                    : enemies;

                List<MenuCell> cells = new List<MenuCell>();
                if (move.TargetScope == MoveTargetScope.Self)
                {
                    cells.Add(new MenuCell(actor.Name, new AttackAction(actor, move)));
                }
                else if (move.TargetScope == MoveTargetScope.WholeTeam)
                {
                    if (targets.Count > 0)
                        cells.Add(new MenuCell("All", new AttackAction(targets[0], move)));
                }
                else
                {
                    for (int i = 0; i < targets.Count; i++)
                        cells.Add(new MenuCell(targets[i].Name, new AttackAction(targets[i], move)));
                }

                grid.AddRow(move.Name, cells);
            }

            if (healAmount > 0)
            {
                List<Combatant> allies = context.AliveAlliesOf(actor);
                List<MenuCell> heals = new List<MenuCell>();
                for (int i = 0; i < allies.Count; i++)
                    heals.Add(new MenuCell(allies[i].Name, new HealAction(allies[i], healAmount)));
                grid.AddRow("Heal", heals);
            }

            grid.AddRow("Wait", new MenuCell("Wait", new WaitAction()));
            grid.SelectFirstEnabled();
            return grid;
        }
    }
}
