using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Rpg.Combat
{
    /// <summary>
    /// Menu di battaglia sullo stesso pannello: mossa -> (oggetto) -> bersaglio.
    /// Resta nascosto finche' il riquadro dei messaggi non ha finito di svanire.
    /// </summary>
    public class BattleMenuController : MonoBehaviour
    {
        private enum MenuStage
        {
            Closed,
            Actions,
            Moves,
            Items,
            Targets
        }

        private const int AttackRow = 0;
        private const int ItemRow = 1;
        private const int DefendRow = 2;
        private const int ActionRowCount = 3;

        [Header("Battaglia")]
        [SerializeField] private BattleRunner runner;
        [SerializeField] private BattleMessageManager messageView;

        [Header("Pannello")]
        [SerializeField] private GameObject menuRoot;
        [SerializeField] private GameObject contentRoot;
        [SerializeField] private Text turnText;
        [SerializeField] private Text hintText;

        [Header("Voci del menu")]
        [SerializeField] private Text[] rowTexts;
        [SerializeField] private Image[] rowFrames;
        [SerializeField] private Color selectedBorderColor = Color.white;
        [SerializeField] private Color normalBorderColor = new Color(0.28f, 0.31f, 0.38f, 1f);
        [SerializeField] private Color selectedRowTextColor = new Color(1f, 0.91f, 0.65f, 1f);
        [SerializeField] private Color normalRowTextColor = Color.white;
        [SerializeField] private Color selectedFillColor = new Color(0.18f, 0.31f, 0.72f, 1f);

        [Header("Statistiche")]
        [SerializeField] private Text actorNameText;
        [SerializeField] private Text statsText;

        [Header("Mosse")]
        [SerializeField] private string attackLabel;
        [SerializeField] private string itemLabel;
        [SerializeField] private string defendLabel;

        private readonly List<Combatant> _targets = new List<Combatant>();
        private Image[] _frames;
        private Image[] _fills;
        private Color[] _fillColors;

        private MenuStage _stage = MenuStage.Closed;
        private Combatant _actor;
        private int _index;
        private int _actionRow;
        private ItemDefinition _selectedItem;
        private MoveDefinition _selectedMove;
        private bool _selectAllTargets;
        private Coroutine _openRoutine;
        private IBattleAction _pendingAction;
        private Combatant _pendingActor;

        private int RowCapacity
        {
            get { return rowTexts != null ? rowTexts.Length : 0; }
        }

        private int RowCount
        {
            get
            {
                if (_stage == MenuStage.Actions) return ActionRowCount;

                if (_stage == MenuStage.Moves)
                {
                    int moves = MoveCount;
                    return moves < RowCapacity ? moves : RowCapacity;
                }

                if (_stage == MenuStage.Items)
                {
                    int count = ItemCount;
                    return count < RowCapacity ? count : RowCapacity;
                }

                if (_stage == MenuStage.Targets) return _targets.Count;
                return 0;
            }
        }

        private int ItemCount
        {
            get
            {
                Inventory inventory = GetInventory();
                return inventory != null ? inventory.Items.Count : 0;
            }
        }

        private int MoveCount
        {
            get { return _actor != null ? _actor.Moves.Count : 0; }
        }

        private void Awake()
        {
            if (runner == null) Debug.LogWarning("[Menu] Assegna il BattleRunner nell'Inspector.");
            if (messageView == null) Debug.LogWarning("[Menu] 'Message View' vuoto: i messaggi della battaglia non verranno mostrati.");

            CacheRows();
            SetMenuVisible(false);
            SetContentVisible(false);
        }

        private void OnEnable()
        {
            if (runner == null) return;

            runner.TurnChanged += OnTurnChanged;
            runner.BattleFinished += OnBattleFinished;
            runner.LogAdded += OnMessageArrived;

            if (messageView != null) messageView.DisplayFinished += OnMessagesFinished;
        }

        private void OnDisable()
        {
            StopOpening();
            RestoreFills();

            if (messageView != null) messageView.DisplayFinished -= OnMessagesFinished;
            if (runner == null) return;

            runner.TurnChanged -= OnTurnChanged;
            runner.BattleFinished -= OnBattleFinished;
            runner.LogAdded -= OnMessageArrived;
        }

        private void Update()
        {
            TrySubmitPending();
            if (_stage == MenuStage.Closed) return;

            MenuInput input = ReadInput();

            if (input.HasDirection) Move(input.Direction);

            if (input.Back)
            {
                Back();
                return;
            }

            if (input.Confirm) Confirm();
        }

        private void OnTurnChanged(Combatant actor)
        {
            if (actor != null && actor.Team == Team.Player)
            {
                BeginOpen(actor);
                return;
            }

            Close();
            if (messageView == null) SetMenuVisible(false);
        }

        private void OnBattleFinished(Team? winner)
        {
            _pendingAction = null;
            Close();
            if (messageView == null) SetMenuVisible(false);
        }

        private void OnMessageArrived(string message)
        {
            SetContentVisible(false);
            SetMenuVisible(true);
        }

        private void OnMessagesFinished()
        {
            if (_stage != MenuStage.Closed)
            {
                SetContentVisible(true);
                return;
            }

            SetContentVisible(false);
            if (!IsPlayerTurn()) SetMenuVisible(false);
        }

        private void Move(MenuDirection direction)
        {
            if (_selectAllTargets) return;

            int count = RowCount;
            if (count <= 0) return;

            if (direction == MenuDirection.Up) _index = (_index - 1 + count) % count;
            else if (direction == MenuDirection.Down) _index = (_index + 1) % count;
            else return;

            Refresh();
        }

        private void Confirm()
        {
            if (_stage == MenuStage.Actions)
            {
                ConfirmAction();
                return;
            }

            if (_stage == MenuStage.Items)
            {
                ConfirmItem();
                return;
            }

            if (_stage == MenuStage.Moves)
            {
                ConfirmMove();
                return;
            }

            if (_stage == MenuStage.Targets) ConfirmTarget();
        }

        private void ConfirmAction()
        {
            if (_index == DefendRow)
            {
                Submit(new DefendAction());
                return;
            }

            _actionRow = _index;

            if (_actionRow == ItemRow)
            {
                OpenItems();
                return;
            }

            OpenMoves();
        }

        private void ConfirmItem()
        {
            ItemDefinition item = ItemAt(_index);
            if (item == null) return;

            _selectedItem = item;
            OpenTargets();
        }

        private void ConfirmMove()
        {
            MoveDefinition move = MoveAt(_index);
            if (move == null) return;

            _selectedMove = move;
            OpenTargets();
        }

        private void ConfirmTarget()
        {
            if (_selectedItem != null)
            {
                Submit(new UseItemAction(_selectedItem, GetInventory(), TargetsToUse()));
                return;
            }

            if (_index < 0 || _index >= _targets.Count || _selectedMove == null) return;

            Submit(new AttackAction(_targets[_index], _selectedMove));
        }

        private IEnumerable<Combatant> TargetsToUse()
        {
            if (_selectAllTargets) return _targets;
            if (_index >= 0 && _index < _targets.Count) return new List<Combatant> { _targets[_index] };
            return _targets;
        }

        private void Back()
        {
            if (_stage == MenuStage.Targets)
            {
                if (_actionRow == ItemRow) OpenItems();
                else OpenMoves();
                return;
            }

            if (_stage == MenuStage.Moves || _stage == MenuStage.Items) BackToActions();
        }

        private void BackToActions()
        {
            _stage = MenuStage.Actions;
            _index = _actionRow;
            _selectedItem = null;
            _selectedMove = null;
            _selectAllTargets = false;
            _targets.Clear();
            Refresh();
        }

        private void OpenItems()
        {
            _actionRow = ItemRow;
            _selectedItem = null;
            _selectAllTargets = false;
            _targets.Clear();

            if (ItemCount == 0)
            {
                Debug.LogWarning("[Menu] Inventario vuoto: aggiungi oggetti al BattleRunner.");
                return;
            }

            _stage = MenuStage.Items;
            _index = 0;
            Refresh();
        }

        private void OpenMoves()
        {
            _actionRow = AttackRow;
            _selectedMove = null;
            _selectedItem = null;
            _selectAllTargets = false;
            _targets.Clear();

            if (MoveCount == 0)
            {
                Debug.LogWarning("[Menu] Nessuna mossa: aggiungi mosse al PlayerBehavior o usa le mosse di base.");
                return;
            }

            _stage = MenuStage.Moves;
            _index = 0;
            Refresh();
        }

        private void OpenTargets()
        {
            BattleContext context = Context();
            if (context == null || _actor == null) return;

            bool item = _actionRow == ItemRow;
            if (item && _selectedItem == null) return;
            if (!item && _selectedMove == null) return;

            _targets.Clear();
            _selectAllTargets = false;

            bool hitsAll = item && _selectedItem.HitsAllEnemies;
            bool allies = item && _selectedItem.IsHealing;

            List<Combatant> candidates = allies
                ? context.AliveAlliesOf(_actor)
                : context.AliveEnemiesOf(_actor);

            for (int i = 0; i < candidates.Count; i++)
            {
                if (!hitsAll && _targets.Count >= RowCapacity) break;
                _targets.Add(candidates[i]);
            }

            if (_targets.Count == 0)
            {
                Debug.LogWarning("[Menu] Nessun bersaglio disponibile per questa scelta.");
                return;
            }

            _stage = MenuStage.Targets;
            _index = 0;
            _selectAllTargets = hitsAll;
            Refresh();
        }

        private void BeginOpen(Combatant actor)
        {
            StopOpening();
            _openRoutine = StartCoroutine(OpenWhenMessagesEnd(actor));
        }

        private IEnumerator OpenWhenMessagesEnd(Combatant actor)
        {
            while (messageView != null && messageView.IsShowing)
            {
                if (!IsCurrentActor(actor))
                {
                    _openRoutine = null;
                    yield break;
                }

                yield return null;
            }

            _openRoutine = null;

            if (_stage != MenuStage.Closed || !IsCurrentActor(actor)) yield break;

            Open(actor);
        }

        private void Open(Combatant actor)
        {
            if (Context() == null) return;

            _actor = actor;
            _actionRow = AttackRow;
            _index = 0;
            _selectedItem = null;
            _selectedMove = null;
            _selectAllTargets = false;
            _targets.Clear();
            _stage = MenuStage.Actions;

            SetMenuVisible(true);
            SetContentVisible(true);
            Refresh();
        }

        private void Close()
        {
            StopOpening();
            _stage = MenuStage.Closed;
            _selectedItem = null;
            _selectedMove = null;
            _selectAllTargets = false;
            _targets.Clear();
            RestoreFills();
            SetContentVisible(false);
        }

        private void Submit(IBattleAction action)
        {
            if (runner == null || action == null) return;

            Combatant actor = _actor;
            Close();

            if (runner.SubmitPlayerAction(action)) return;

            _pendingAction = action;
            _pendingActor = actor;
            Open(actor);
        }

        private void TrySubmitPending()
        {
            if (_pendingAction == null || runner == null || runner.Battle == null) return;

            if (runner.Battle.CurrentActor != _pendingActor)
            {
                _pendingAction = null;
                return;
            }

            if (!runner.SubmitPlayerAction(_pendingAction)) return;
            _pendingAction = null;
        }

        private void StopOpening()
        {
            if (_openRoutine == null) return;

            StopCoroutine(_openRoutine);
            _openRoutine = null;
        }

        private BattleContext Context()
        {
            if (runner == null || runner.Battle == null) return null;
            return runner.Battle.Context;
        }

        private Inventory GetInventory()
        {
            return runner != null ? runner.Inventory : null;
        }

        private ItemDefinition ItemAt(int row)
        {
            Inventory inventory = GetInventory();
            if (inventory == null || row < 0 || row >= inventory.Items.Count || row >= RowCapacity) return null;
            return inventory.Items[row].Item;
        }

        private MoveDefinition MoveAt(int row)
        {
            if (_actor == null) return null;

            IReadOnlyList<MoveDefinition> moves = _actor.Moves;
            if (row < 0 || row >= moves.Count || row >= RowCapacity) return null;
            return moves[row];
        }

        private bool IsPlayerTurn()
        {
            if (runner == null || runner.Battle == null) return false;
            if (runner.Battle.Phase == BattlePhase.Finished) return false;

            Combatant actor = runner.Battle.CurrentActor;
            return actor != null && actor.Team == Team.Player;
        }

        private bool IsCurrentActor(Combatant actor)
        {
            if (actor == null || runner == null || runner.Battle == null) return false;
            if (runner.Battle.Phase == BattlePhase.Finished) return false;

            return runner.Battle.CurrentActor == actor;
        }

        private void SetMenuVisible(bool visible)
        {
            if (menuRoot != null && menuRoot != gameObject) menuRoot.SetActive(visible);
        }

        private void SetContentVisible(bool visible)
        {
            if (contentRoot != null)
            {
                contentRoot.SetActive(visible);
                return;
            }

            SetActive(turnText, visible);
            SetActive(hintText, visible);
            SetActive(actorNameText, visible);
            SetActive(statsText, visible);

            if (rowTexts == null) return;
            for (int i = 0; i < rowTexts.Length; i++) SetActive(rowTexts[i], visible);
        }

        private static void SetActive(Text text, bool visible)
        {
            if (text != null) text.gameObject.SetActive(visible);
        }

        private void CacheRows()
        {
            int count = RowCapacity;
            _frames = new Image[count];
            _fills = new Image[count];
            _fillColors = new Color[count];

            for (int i = 0; i < count; i++)
            {
                Text label = rowTexts[i];
                Transform row = label != null ? label.transform.parent : null;

                Image fill = row != null ? row.GetComponent<Image>() : null;
                Image frame = AssignedFrame(i);

                if (frame == null || frame == fill)
                {
                    Image parent = fill != null && fill.transform.parent != null
                        ? fill.transform.parent.GetComponent<Image>()
                        : null;
                    frame = parent != null ? parent : fill;
                }

                _frames[i] = frame;
                _fills[i] = fill != null && fill != frame ? fill : null;
                _fillColors[i] = _fills[i] != null ? _fills[i].color : Color.clear;
            }
        }

        private Image AssignedFrame(int index)
        {
            if (rowFrames == null || index >= rowFrames.Length) return null;
            return rowFrames[index];
        }

        private void RestoreFills()
        {
            if (_fills == null || _fillColors == null) return;

            for (int i = 0; i < _fills.Length; i++)
                if (_fills[i] != null) _fills[i].color = _fillColors[i];
        }

        private void Refresh()
        {
            if (turnText != null) turnText.text = TurnTitle();
            if (hintText != null) hintText.text = HintLine();

            RefreshStats();
            RefreshRows();
        }

        private string TurnTitle()
        {
            if (_stage == MenuStage.Moves) return "Quale azione vuoi effettuare?";
            if (_stage == MenuStage.Items) return "Quale oggetto vuoi selezionare?";
            if (_stage == MenuStage.Targets)
                return _actionRow == AttackRow ? "Scegli il bersaglio" : "Su chi vuoi usarlo";

            return _actor != null ? "Turno di " + _actor.Name : string.Empty;
        }

        private string HintLine()
        {
            if (_stage == MenuStage.Moves) return "W/S mossa   Invio conferma   Esc indietro";
            if (_stage == MenuStage.Items) return "W/S oggetto   Invio conferma   Esc indietro";

            if (_stage == MenuStage.Targets)
            {
                return _selectAllTargets
                    ? "Tutti i nemici   Invio conferma   Esc indietro"
                    : "W/S bersaglio   Invio conferma   Esc indietro";
            }

            return "W/S scegli   Invio conferma";
        }

        private string ActionLabel(int row)
        {
            if (row == AttackRow) return attackLabel;
            if (row == ItemRow) return itemLabel;
            return defendLabel;
        }

        private string RowLabel(int row)
        {
            if (_stage == MenuStage.Actions) return ActionLabel(row);

            if (_stage == MenuStage.Moves)
            {
                MoveDefinition move = MoveAt(row);
                return move != null ? move.Name + " (" + move.Power + ")" : string.Empty;
            }

            if (_stage == MenuStage.Items)
            {
                ItemDefinition item = ItemAt(row);
                return item != null ? item.Name : string.Empty;
            }

            return _targets[row].Name;
        }

        private void RefreshStats()
        {
            if (_actor == null) return;

            if (actorNameText != null)
                actorNameText.text = _actor.Team == Team.Player
                    ? _actor.Name + "  Lv." + _actor.Level
                    : _actor.Name;
            if (statsText == null) return;

            statsText.text = StatLine("HP", _actor.Hp + "/" + _actor.MaxHp)
                + StatLine("ATK", _actor.Attack.ToString())
                + StatLine("DEF", _actor.Defense.ToString())
                + StatLine("SPD", _actor.Speed.ToString());
        }

        private static string StatLine(string label, string value)
        {
            return "\n" + label.PadRight(6) + value;
        }

        private void RefreshRows()
        {
            if (rowTexts == null) return;

            int rows = RowCount;

            for (int i = 0; i < rowTexts.Length; i++)
            {
                bool used = i < rows;
                bool selected = used && (_selectAllTargets || i == _index);

                if (rowTexts[i] != null)
                {
                    rowTexts[i].text = used ? RowLabel(i) : string.Empty;
                    rowTexts[i].color = selected ? selectedRowTextColor : normalRowTextColor;
                }

                if (_fills != null && i < _fills.Length && _fills[i] != null)
                    _fills[i].color = selected ? selectedFillColor : _fillColors[i];

                if (_frames == null || i >= _frames.Length || _frames[i] == null) continue;

                _frames[i].gameObject.SetActive(used);
                if (used) _frames[i].color = selected ? selectedBorderColor : normalBorderColor;
            }
        }

        private struct MenuInput
        {
            public MenuDirection Direction;
            public bool HasDirection;
            public bool Confirm;
            public bool Back;

            public void SetDirection(MenuDirection direction)
            {
                Direction = direction;
                HasDirection = true;
            }
        }

        private static MenuInput ReadInput()
        {
            MenuInput input = new MenuInput();

#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame)
                    input.SetDirection(MenuDirection.Up);
                else if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
                    input.SetDirection(MenuDirection.Down);
                else if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
                    input.SetDirection(MenuDirection.Left);
                else if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
                    input.SetDirection(MenuDirection.Right);

                input.Confirm = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
                input.Back = keyboard.escapeKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame;
            }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
            if (!input.HasDirection)
            {
                if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
                    input.SetDirection(MenuDirection.Up);
                else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
                    input.SetDirection(MenuDirection.Down);
                else if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
                    input.SetDirection(MenuDirection.Left);
                else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
                    input.SetDirection(MenuDirection.Right);
            }

            if (!input.Confirm && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                input.Confirm = true;

            if (!input.Back && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)))
                input.Back = true;
#endif

            return input;
        }
    }
}
