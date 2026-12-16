using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Combat
{
    /// <summary>
    /// Pannello di destra: una riga per statistica modificata (ATK, DEF, SPD),
    /// con la somma dei buff e debuff attivi. Sparisce quando non ci sono effetti.
    /// </summary>
    public sealed class BattleEffectsPanel : MonoBehaviour
    {
        [Header("Riferimenti")]
        [SerializeField] private BattleRunner runner;
        [SerializeField] private Text legacyName;
        [SerializeField] private Text legacyStats;
        [SerializeField] private Font labelFont;

        [Header("Righe")]
        [SerializeField] private int fontSize = 28;
        [SerializeField] private float lineHeight = 34f;
        [SerializeField] private float padding = 12f;
        [SerializeField] private Color textColor = new Color(0.8666667f, 0.89411765f, 1f, 1f);

        private static readonly StatType[] DisplayedStats =
        {
            StatType.Attack,
            StatType.Defense,
            StatType.Speed
        };

        private readonly List<GameObject> _rows = new List<GameObject>();
        private RectTransform _rect;
        private CanvasGroup _group;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            if (runner == null) runner = GetComponentInParent<BattleRunner>();
            if (labelFont == null) labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();

            // I vecchi testi (nome e statistiche) restano in scena ma non si vedono piu'.
            if (legacyName != null) legacyName.gameObject.SetActive(false);
            if (legacyStats != null) legacyStats.gameObject.SetActive(false);

            SetVisible(false);
        }

        private void OnEnable()
        {
            if (runner != null) runner.TurnChanged += OnTurnChanged;
            RefreshCurrent();
        }

        private void OnDisable()
        {
            if (runner != null) runner.TurnChanged -= OnTurnChanged;
        }

        private void OnTurnChanged(Combatant actor)
        {
            Refresh(actor);
        }

        private void RefreshCurrent()
        {
            if (runner == null || runner.Battle == null)
            {
                SetVisible(false);
                return;
            }

            Refresh(runner.Battle.CurrentActor);
        }

        private void Refresh(Combatant actor)
        {
            int lines = actor != null ? CountLines(actor) : 0;
            ClearRows();

            if (lines == 0)
            {
                SetVisible(false);
                return;
            }

            Build(actor, lines);
            SetVisible(true);
        }

        private void Build(Combatant actor, int lines)
        {
            _rect.sizeDelta = new Vector2(_rect.sizeDelta.x, padding * 2f + lines * lineHeight);

            int row = 0;
            for (int i = 0; i < DisplayedStats.Length; i++)
            {
                int percent = GetNetPercent(actor, DisplayedStats[i]);
                if (percent == 0) continue;

                AddRow(row, FormatSigned(percent) + "% " + StatLabel(DisplayedStats[i]));
                row++;
            }
        }

        private void AddRow(int index, string effect)
        {
            GameObject rowGo = new GameObject("Effect " + (index + 1), typeof(RectTransform));
            rowGo.layer = 5;

            RectTransform row = (RectTransform)rowGo.transform;
            row.SetParent(transform, false);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(-padding * 2f, lineHeight);
            row.anchoredPosition = new Vector2(0f, -padding - index * lineHeight);

            _rows.Add(rowGo);

            CreateText(row, effect, 0f, 1f, TextAnchor.MiddleLeft);
        }

        private void CreateText(RectTransform parent, string value, float minX, float maxX, TextAnchor alignment)
        {
            GameObject go = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.layer = 5;

            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(minX, 0f);
            rect.anchorMax = new Vector2(maxX, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Text text = go.GetComponent<Text>();
            text.font = labelFont;
            text.fontSize = fontSize;
            text.color = textColor;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = value;
        }

        private void ClearRows()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i] == null) continue;

                // Spente subito: Destroy elimina a fine frame e le vecchie righe coprirebbero le nuove.
                _rows[i].SetActive(false);
                Destroy(_rows[i]);
            }

            _rows.Clear();
        }

        private void SetVisible(bool visible)
        {
            if (_group == null) return;

            _group.alpha = visible ? 1f : 0f;
            _group.blocksRaycasts = visible;
            _group.interactable = visible;
        }

        private static int CountLines(Combatant actor)
        {
            int lines = 0;
            for (int i = 0; i < DisplayedStats.Length; i++)
                if (GetNetPercent(actor, DisplayedStats[i]) != 0) lines++;

            return lines;
        }

        /// <summary>Modificatori percentuali attivi moltiplicati tra loro, come fa Combatant.GetStat.</summary>
        private static int GetNetPercent(Combatant actor, StatType stat)
        {
            float multiplier = 1f;
            for (int i = 0; i < actor.Effects.Count; i++)
            {
                StatusEffect effect = actor.Effects[i];
                for (int m = 0; m < effect.Modifiers.Count; m++)
                {
                    StatModifier modifier = effect.Modifiers[m];
                    if (modifier.Stat == stat) multiplier *= 1f + modifier.Percent;
                }
            }

            return Mathf.RoundToInt((multiplier - 1f) * 100f);
        }

        private static string FormatSigned(int value)
        {
            return value > 0 ? "+" + value : value.ToString();
        }

        private static string StatLabel(StatType stat)
        {
            switch (stat)
            {
                case StatType.MaxHp: return "hp";
                case StatType.Attack: return "atk";
                case StatType.Defense: return "def";
                default: return "spd";
            }
        }
    }
}
