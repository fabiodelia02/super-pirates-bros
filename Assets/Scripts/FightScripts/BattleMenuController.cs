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
    /// Menu di battaglia sullo stesso pannello: mossa -> bersaglio.
    /// Resta nascosto finche' il riquadro dei messaggi non ha finito di svanire.
    /// </summary>
    public class BattleMenuController : MonoBehaviour
    {
        private enum MenuStage
        {
            Closed,
            Actions,
            Moves,
            Targets
        }

        private const int AttackRow = 0;
        private const int DefendRow = 1;
        private const int ActionRowCount = 2;

        [Header("Battaglia")]
        [SerializeField] private BattleRunner runner;
        [SerializeField] private BattleMessageManager messageView;
        [SerializeField] private BattleSfx sfx;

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

        [Header("Descrizione della mossa")]
        [SerializeField] private Text moveEffectText;

        [Header("Mosse")]
        [SerializeField] private string attackLabel;
        [SerializeField] private string defendLabel;

        private readonly List<Combatant> _targets = new List<Combatant>();
        private Image[] _frames;
        private Image[] _fills;
        private Color[] _fillColors;
        private Text[] _powerTexts;

        private MenuStage _stage = MenuStage.Closed;
        private Combatant _actor;
        private int _index;
        private int _actionRow;
        private MoveDefinition _selectedMove;
        private bool _selectAllTargets;
        private Coroutine _openRoutine;
        private IBattleAction _pendingAction;
        private Combatant _pendingActor;
        private TargetArrow _arrow;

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

                if (_stage == MenuStage.Targets) return _targets.Count;
                return 0;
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
            CreatePowerTexts();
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
            if (_arrow != null) _arrow.Hide();

            if (messageView != null) messageView.DisplayFinished -= OnMessagesFinished;
            if (runner == null) return;

            runner.TurnChanged -= OnTurnChanged;
            runner.BattleFinished -= OnBattleFinished;
            runner.LogAdded -= OnMessageArrived;
        }

        private void Update()
        {
            TrySubmitPending();
            if (PauseManager.BlockInputThisFrame) return;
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

            if (count > 1) PlayCursor();
            Refresh();
        }

        private void Confirm()
        {
            if (_stage == MenuStage.Actions)
            {
                ConfirmAction();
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
                PlayFinal();
                Submit(new DefendAction());
                return;
            }

            PlayConfirm();
            _actionRow = _index;
            OpenMoves();
        }

        private void ConfirmMove()
        {
            MoveDefinition move = MoveAt(_index);
            if (move == null) return;

            if (_actor != null && !_actor.IsMoveReady(move))
            {
                Debug.LogWarning("[Menu] " + move.Name + " e' in cooldown.");
                return;
            }

            if (move.TargetScope == MoveTargetScope.Self)
            {
                PlayFinal();
                Submit(new AttackAction(_actor, move));  // Self: nessun bersaglio da scegliere
                return;
            }

            PlayConfirm();
            _selectedMove = move;
            OpenTargets();
        }

        private void ConfirmTarget()
        {
            if (_index < 0 || _index >= _targets.Count || _selectedMove == null) return;

            PlayFinal();
            Submit(new AttackAction(_targets[_index], _selectedMove));
        }

        private void PlayCursor()
        {
            if (sfx != null) sfx.PlayCursor();
        }

        private void PlayConfirm()
        {
            if (sfx != null) sfx.PlayConfirm();
        }

        private void PlayFinal()
        {
            if (sfx != null) sfx.PlayFinal();
        }

        private void PlayBack()
        {
            if (sfx != null) sfx.PlayBack();
        }

        private void Back()
        {
            if (_stage == MenuStage.Targets)
            {
                PlayBack();
                OpenMoves();
                return;
            }

            if (_stage == MenuStage.Moves)
            {
                PlayBack();
                BackToActions();
            }
        }

        private void BackToActions()
        {
            _stage = MenuStage.Actions;
            _index = _actionRow;
            _selectedMove = null;
            _selectAllTargets = false;
            _targets.Clear();
            Refresh();
        }

        private void OpenMoves()
        {
            _actionRow = AttackRow;
            _selectedMove = null;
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

            if (_selectedMove == null) return;

            _targets.Clear();
            _selectAllTargets = false;

            bool hitsAll = _selectedMove.TargetScope == MoveTargetScope.WholeTeam;
            bool allies = _selectedMove.TargetTeam == MoveTargetTeam.Ally;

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
            _selectedMove = null;
            _selectAllTargets = false;
            _targets.Clear();
            RestoreFills();
            if (_arrow != null) _arrow.Hide();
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

            if (_powerTexts == null) return;
            for (int i = 0; i < _powerTexts.Length; i++) SetActive(_powerTexts[i], visible);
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
            RefreshMoveDescription();
            RefreshRows();
            RefreshArrow();
        }

        private void RefreshArrow()
        {
            TargetArrow arrow = Arrow();
            if (arrow == null) return;

            if (_stage != MenuStage.Targets || _selectAllTargets || _index < 0 || _index >= _targets.Count)
            {
                arrow.Hide();
                return;
            }

            arrow.Show(runner != null ? runner.BodyOf(_targets[_index]) : null);
        }

        private TargetArrow Arrow()
        {
            if (_arrow != null || runner == null) return _arrow;

            _arrow = runner.GetComponent<TargetArrow>();
            if (_arrow == null) _arrow = runner.gameObject.AddComponent<TargetArrow>();
            return _arrow;
        }

        private string TurnTitle()
        {
            if (_stage == MenuStage.Moves) return "Which action do you want to take?";
            if (_stage == MenuStage.Targets) return "Choose the target";

            return _actor != null ? _actor.Name + "'s turn" : string.Empty;
        }

        private string HintLine()
        {
            if (_stage == MenuStage.Moves) return "W/S move   Enter confirm   Backspace back";

            if (_stage == MenuStage.Targets)
            {
                if (!_selectAllTargets) return "W/S target   Enter confirm   Backspace back";

                bool allies = _selectedMove != null && _selectedMove.TargetTeam == MoveTargetTeam.Ally;
                return (allies ? "All allies" : "All enemies") + "   Enter confirm   Backspace back";
            }

            return "W/S choose   Enter confirm";
        }

        private string ActionLabel(int row)
        {
            if (row == AttackRow) return attackLabel;
            return defendLabel;
        }

        private string RowLabel(int row)
        {
            if (_stage == MenuStage.Actions) return ActionLabel(row);

            if (_stage == MenuStage.Moves)
            {
                MoveDefinition move = MoveAt(row);
                if (move == null) return string.Empty;

                return move.Name;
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

            statsText.text = StatLine("HP", StatType.MaxHp, _actor.Hp + "/" + _actor.MaxHp)
                + "\n" + StatLine("ATK", StatType.Attack, _actor.Attack.ToString())
                + "\n" + StatLine("DEF", StatType.Defense, _actor.Defense.ToString())
                + "\n" + StatLine("SPD", StatType.Speed, _actor.Speed.ToString());
        }

        private string StatLine(string label, StatType stat, string value)
        {
            int increase = _actor.GetStat(stat) - _actor.BaseStats.Get(stat);
            string bonus = increase > 0 ? " (+" + increase + ")" : string.Empty;
            return label.PadRight(6) + value + bonus;
        }

        private void RefreshMoveDescription()
        {
            if (moveEffectText == null) return;

            MoveDefinition move = null;
            if (_stage == MenuStage.Moves) move = MoveAt(_index);
            else if (_stage == MenuStage.Targets) move = _selectedMove;

            if (move == null)
            {
                moveEffectText.text = string.Empty;
                return;
            }

            string effect = DescribeMove(move);
            if (move.Cooldown <= 0)
            {
                moveEffectText.text = effect;
                return;
            }

            int cooldown = _actor != null ? _actor.GetCooldown(move) : 0;
            string cooldownLine = "Cooldown: " + cooldown;

            moveEffectText.text = string.IsNullOrEmpty(effect)
                ? cooldownLine
                : effect + "\n\n" + cooldownLine;
        }

        private static string DescribeMove(MoveDefinition move)
        {
            if (move == null || move.Effect == MoveEffect.None || move.EffectPercent == 0) return string.Empty;

            string text;
            if (move.Effect == MoveEffect.CriticalChanceBonus)
            {
                text = "Crit chance +" + move.EffectPercent + "% this turn.";
            }
            else if (move.Effect == MoveEffect.PartyHeal)
            {
                text = string.Format("Heal {0}% of max HP {1}.", move.EffectPercent, HealTarget(move));
            }
            else
            {
                string stat;
                switch (move.Effect)
                {
                    case MoveEffect.LowerDefense:
                    case MoveEffect.PartyDefenseUp:
                    case MoveEffect.PartyDefenseDown:
                        stat = "DEF";
                        break;
                    case MoveEffect.LowerAttack:
                    case MoveEffect.PartyAttackUp:
                    case MoveEffect.AttackUp:
                    case MoveEffect.PartyAttackDown:
                        stat = "ATK";
                        break;
                    case MoveEffect.PartySpeedDown:
                    case MoveEffect.SpeedDown:
                        stat = "SPD";
                        break;
                    default:
                        stat = "SPD";
                        break;
                }

                string amount = (move.EffectPercent > 0 ? "+" : "") + move.EffectPercent + "%";
                text = string.Format("{0} {1} {2} for {3} turns.", stat, amount, StatTarget(move), move.EffectTurns);
            }

            if (move.EffectChance < 100)
                text = move.EffectChance + "% chance: " + text;

            return text;
        }

        private static string StatTarget(MoveDefinition move)
        {
            if (move.TargetScope == MoveTargetScope.Self)
                return "to the user";

            if (move.TargetScope == MoveTargetScope.WholeTeam)
                return move.TargetTeam == MoveTargetTeam.Ally ? "to the ally team" : "to all enemies";

            return move.TargetTeam == MoveTargetTeam.Ally ? "to the ally" : "to the target";
        }

        private static string HealTarget(MoveDefinition move)
        {
            if (move.TargetScope == MoveTargetScope.Self)
                return "of the user";

            if (move.TargetScope == MoveTargetScope.WholeTeam)
                return move.TargetTeam == MoveTargetTeam.Ally ? "of the ally team" : "of all enemies";

            return move.TargetTeam == MoveTargetTeam.Ally ? "of the ally" : "of the target";
        }

        private string PowerLabel(int row)
        {
            MoveDefinition move = MoveAt(row);
            return move != null && move.Power > 0 ? "power: " + move.Power : string.Empty;
        }

        private void CreatePowerTexts()
        {
            if (rowTexts == null) return;

            _powerTexts = new Text[rowTexts.Length];
            for (int i = 0; i < rowTexts.Length; i++)
            {
                Text label = rowTexts[i];
                if (label == null || label.transform.parent == null) continue;

                RectTransform labelRect = label.rectTransform;
                labelRect.offsetMax = new Vector2(-170f, labelRect.offsetMax.y);

                GameObject go = new GameObject("Power", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                go.layer = 5;

                RectTransform rect = (RectTransform)go.transform;
                rect.SetParent(label.transform.parent, false);
                rect.anchorMin = new Vector2(1f, 0f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.sizeDelta = new Vector2(160f, 0f);
                rect.anchoredPosition = new Vector2(-12f, 0f);

                Text text = go.GetComponent<Text>();
                text.font = label.font;
                text.fontSize = label.fontSize;
                text.fontStyle = label.fontStyle;
                text.alignment = TextAnchor.MiddleRight;
                text.color = normalRowTextColor;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.raycastTarget = false;
                text.text = string.Empty;

                _powerTexts[i] = text;
            }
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

                if (_powerTexts != null && i < _powerTexts.Length && _powerTexts[i] != null)
                {
                    _powerTexts[i].text = used && _stage == MenuStage.Moves ? PowerLabel(i) : string.Empty;
                    _powerTexts[i].color = selected ? selectedRowTextColor : normalRowTextColor;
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
