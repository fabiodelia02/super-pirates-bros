using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Rpg.Combat
{
    /// <summary>
    /// Menu del turno del giocatore: WASD (o frecce) muovono il cursore, Invio conferma.
    /// Non contiene regole: chiede alla UIGrid l'azione scelta e la passa al BattleRunner.
    /// I testi sono opzionali: il menu funziona anche senza UI, leggendo la Console.
    /// </summary>
    public class BattleMenuController : MonoBehaviour
    {
        [Header("Battaglia")]
        [Tooltip("Il BattleRunner che sta eseguendo la battaglia.")]
        [SerializeField] private BattleRunner runner;

        [Header("UI (opzionale)")]
        [Tooltip("Pannello da mostrare/nascondere. NON assegnare il GameObject di questo script: verrebbe disattivato.")]
        [SerializeField] private GameObject menuRoot;
        [SerializeField] private Text titleText;
        [Tooltip("Un Text per ogni riga: Attacca, Cura, Attendi. Le righe in piu' restano vuote.")]
        [SerializeField] private Text[] rowTexts;
        [SerializeField] private Text hintText;

        [Header("Contenuto del menu")]
        [Tooltip("Quanto cura ogni bersaglio. 0 = la riga Cura non compare.")]
        [SerializeField] private int healAmount = 20;

        private UIGrid _grid;
        private IBattleAction _pendingAction;
        private Combatant _pendingActor;

        private void Awake()
        {
            if (runner == null) Debug.LogWarning("[Menu] Assegna il BattleRunner nell'Inspector.");
            SetMenuVisible(false);
        }

        private void OnEnable()
        {
            if (runner == null) return;
            runner.TurnChanged += OnTurnChanged;
            runner.BattleFinished += OnBattleFinished;
        }

        private void OnDisable()
        {
            if (runner == null) return;
            runner.TurnChanged -= OnTurnChanged;
            runner.BattleFinished -= OnBattleFinished;
        }

        private void OnTurnChanged(Combatant actor)
        {
            if (actor != null && actor.Team == Team.Player) Open(actor);
            else Close();
        }

        private void OnBattleFinished(Team? winner)
        {
            _pendingAction = null;
            Close();
        }

        private void Update()
        {
            TrySubmitPending();
            if (_grid == null) return;

            MenuDirection direction;
            if (TryReadDirection(out direction))
            {
                if (_grid.Move(direction)) Refresh();
            }

            if (!ReadConfirm()) return;

            IBattleAction action;
            if (_grid.TryConfirm(out action)) Submit(action);
            else Debug.Log("[Menu] Voce non disponibile: il turno non viene consumato.");
        }

        private void Open(Combatant actor)
        {
            BattleContext context = runner != null && runner.Battle != null ? runner.Battle.Context : null;
            if (context == null) return;

            _grid = UIGrid.BuildTurnMenu(actor, context, healAmount);
            SetMenuVisible(true);
            Refresh();
        }

        private void Close()
        {
            _grid = null;
            SetMenuVisible(false);
        }

        /// <summary>Chiude il menu e consegna l'azione; se il motore non e' ancora in ascolto, riprova.</summary>
        private void Submit(IBattleAction action)
        {
            if (runner == null) return;

            Combatant actor = _grid.Actor;
            Close();

            if (runner.SubmitPlayerAction(action)) return;

            _pendingAction = action;
            _pendingActor = actor;
            Open(actor);
        }

        private void TrySubmitPending()
        {
            if (_pendingAction == null || runner == null || runner.Battle == null) return;

            // Il turno e' cambiato: la scelta vecchia non vale piu'.
            if (runner.Battle.CurrentActor != _pendingActor)
            {
                _pendingAction = null;
                return;
            }

            if (!runner.SubmitPlayerAction(_pendingAction)) return;
            _pendingAction = null;
        }

        private void SetMenuVisible(bool visible)
        {
            if (menuRoot != null && menuRoot != gameObject) menuRoot.SetActive(visible);
        }

        private void Refresh()
        {
            if (_grid == null) return;

            if (titleText != null) titleText.text = "Turno di " + _grid.Actor.Name;
            if (hintText != null) hintText.text = "W/S voce   A/D bersaglio   Invio conferma";

            if (rowTexts == null) return;

            int labelWidth = 0;
            for (int row = 0; row < _grid.RowCount; row++)
                if (_grid.RowLabel(row).Length > labelWidth) labelWidth = _grid.RowLabel(row).Length;

            for (int row = 0; row < rowTexts.Length; row++)
            {
                Text line = rowTexts[row];
                if (line == null) continue;
                line.text = row < _grid.RowCount ? BuildRowText(row, labelWidth) : string.Empty;
            }
        }

        private string BuildRowText(int row, int labelWidth)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(row == _grid.RowIndex ? "> " : "  ");
            builder.Append(_grid.RowLabel(row).PadRight(labelWidth));
            builder.Append("   ");

            IReadOnlyList<MenuCell> cells = _grid.RowCells(row);
            for (int column = 0; column < cells.Count; column++)
            {
                MenuCell cell = cells[column];
                if (cell == null || cell.IsEmpty) continue;

                bool selected = row == _grid.RowIndex && column == _grid.ColumnIndex;

                if (selected)
                {
                    builder.Append(_grid.IsEnabled(row, column) ? "<color=#FFD45E><b>[" : "<color=#FF6B6B><b>[");
                    builder.Append(cell.Label).Append("]</b></color>");
                }
                else if (_grid.IsEnabled(row, column))
                {
                    builder.Append(cell.Label);
                }
                else
                {
                    builder.Append("<color=#8A8A8A>").Append(cell.Label).Append("</color>");
                }

                builder.Append("   ");
            }

            return builder.ToString();
        }

        private static bool ReadConfirm()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) return true;
#endif
            return false;
        }

        private static bool TryReadDirection(out MenuDirection direction)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame)
                {
                    direction = MenuDirection.Up;
                    return true;
                }
                if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
                {
                    direction = MenuDirection.Down;
                    return true;
                }
                if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
                {
                    direction = MenuDirection.Left;
                    return true;
                }
                if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
                {
                    direction = MenuDirection.Right;
                    return true;
                }
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            {
                direction = MenuDirection.Up;
                return true;
            }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                direction = MenuDirection.Down;
                return true;
            }
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
            {
                direction = MenuDirection.Left;
                return true;
            }
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
            {
                direction = MenuDirection.Right;
                return true;
            }
#endif
            direction = MenuDirection.Up;
            return false;
        }
    }
}
