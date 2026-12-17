using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Combat
{
    /// <summary>
    /// Barre vita della battaglia: party incolonnato a sinistra, nemici a destra.
    /// Le righe nascono dai combattenti reali quando la battaglia parte,
    /// cosi' il numero di barre segue sempre quello dei combattenti in scena.
    /// </summary>
    public sealed class BattleHealthBars : MonoBehaviour
    {
        private sealed class Bar
        {
            public Combatant Combatant;
            public RectTransform Fill;
            public Image FillImage;
            public Text Label;
            public Text HpText;
            public float DisplayedHp;
            public RectTransform Row;
            public bool Enemy;
            public bool Leaving;
            public float LeaveX;
            public bool Depleted;
        }

        private static readonly List<Combatant> _tracked = new List<Combatant>();

        /// <summary>Scatta quando la barra di un combattente arriva a zero.</summary>
        public static event Action<Combatant> BarDepleted;

        /// <summary>True se questo combattente ha una barra in scena.</summary>
        public static bool Tracks(Combatant combatant)
        {
            return _tracked.Contains(combatant);
        }

        [Header("Riferimenti")]
        [SerializeField] private BattleRunner runner;
        [SerializeField] private Font labelFont;

        [Header("Disposizione")]
        [SerializeField] private float marginX = 32f;
        [SerializeField] private float marginY = 32f;
        [SerializeField] private float barWidth = 260f;
        [SerializeField] private float barHeight = 22f;
        [SerializeField] private float labelHeight = 20f;
        [SerializeField] private float rowSpacing = 14f;
        [SerializeField] private int fontSize = 18;
        [SerializeField] private float hpTextWidth = 70f;
        [SerializeField] private float hpGap = 8f;
        [SerializeField] private float borderWidth = 2f;
        [Tooltip("Punti vita al secondo mentre barra e numero raggiungono il valore reale.")]
        [SerializeField] private float hpAnimationSpeed = 40f;
        [Tooltip("Secondi per far uscire la barra del nemico sconfitto.")]
        [SerializeField] private float barExitSeconds = 0.12f;
        [Tooltip("Secondi per riallineare le barre nemiche rimaste.")]
        [SerializeField] private float barMoveSeconds = 0.35f;
        [Tooltip("Pixel di scorrimento verso il centro della barra del combattente di turno.")]
        [SerializeField] private float activeShiftX = 28f;
        [Tooltip("Secondi per lo scorrimento della barra del combattente di turno.")]
        [SerializeField] private float activeShiftSeconds = 0.2f;

        [Header("Colori")]
        [SerializeField] private Color healthyColor = new Color(0.7f, 1f, 0.1f);
        [SerializeField] private Color warningColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] private Color criticalColor = new Color(1f, 0.25f, 0.2f);
        [SerializeField] private Color backgroundColor = new Color(0.08f, 0.08f, 0.08f, 0.85f);
        [SerializeField] private Color labelColor = Color.white;
        [SerializeField] private Color borderColor = Color.white;
        [SerializeField] private Color defeatedColor = new Color(1f, 1f, 1f, 0.35f);

        [Header("Soglie")]
        [Range(0f, 1f)] [SerializeField] private float warningThreshold = 0.5f;
        [Range(0f, 1f)] [SerializeField] private float criticalThreshold = 0.25f;

        private readonly List<Bar> _bars = new List<Bar>();
        private readonly List<Bar> _enemyBars = new List<Bar>();
        private RectTransform _enemyPanel;
        private Combatant _activeCombatant;
        private bool _built;

        private void Awake()
        {
            if (runner == null) runner = GetComponent<BattleRunner>();
            if (labelFont == null) labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.BattleCreated += OnBattleCreated;
                runner.TurnPresented += OnTurnPresented;
            }
            DefeatFade.Faded += OnCombatantFaded;
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.BattleCreated -= OnBattleCreated;
                runner.TurnPresented -= OnTurnPresented;
            }
            DefeatFade.Faded -= OnCombatantFaded;
        }

        private void OnTurnPresented(Combatant actor)
        {
            _activeCombatant = actor;
        }

        /// <summary>Costruisce le barre prima del primo turno, cosi' anche il primo colpo si anima.</summary>
        private void OnBattleCreated(BattleSystem battle)
        {
            if (_built || battle == null || battle.Context == null) return;
            Build(battle.Context.Combatants);
        }

        private void Update()
        {
            if (!_built)
            {
                // BattleRunner crea la battaglia nel suo Start: le barre aspettano che esista.
                if (runner == null || runner.Battle == null || runner.Battle.Context == null) return;
                Build(runner.Battle.Context.Combatants);
            }

            for (int i = 0; i < _bars.Count; i++) Refresh(_bars[i]);

            UpdateLayout();
        }

        private void Build(IReadOnlyList<Combatant> combatants)
        {
            _tracked.Clear();

            Canvas canvas = CreateCanvas();
            RectTransform root = (RectTransform)canvas.transform;

            BuildColumn(root, combatants, Team.Player);
            BuildColumn(root, combatants, Team.Enemy);

            _built = true;
        }

        private void BuildColumn(RectTransform root, IReadOnlyList<Combatant> combatants, Team team)
        {
            bool rightSide = team == Team.Enemy;

            GameObject panelGo = CreateUIObject(rightSide ? "EnemyBars" : "PartyBars");
            RectTransform panel = panelGo.GetComponent<RectTransform>();
            panel.SetParent(root, false);
            panel.anchorMin = new Vector2(rightSide ? 1f : 0f, 1f);
            panel.anchorMax = panel.anchorMin;
            panel.pivot = new Vector2(rightSide ? 1f : 0f, 1f);
            panel.anchoredPosition = new Vector2(rightSide ? -marginX : marginX, -marginY);
            if (rightSide) _enemyPanel = panel;

            int count = 0;
            for (int i = 0; i < combatants.Count; i++)
            {
                Combatant combatant = combatants[i];
                if (combatant.Team != team) continue;

                AddBar(panel, combatant, count, rightSide, combatant.Name);
                count++;
            }

            float rowHeight = labelHeight + barHeight;
            float height = count * rowHeight + Mathf.Max(0, count - 1) * rowSpacing;
            panel.sizeDelta = new Vector2(barWidth + hpGap + hpTextWidth, height);
        }

        private void AddBar(RectTransform panel, Combatant combatant, int index, bool rightSide, string label)
        {
            float rowHeight = labelHeight + barHeight;

            GameObject rowGo = CreateUIObject("Bar " + (index + 1));
            RectTransform row = rowGo.GetComponent<RectTransform>();
            row.SetParent(panel, false);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0f, 1f);
            row.sizeDelta = new Vector2(0f, rowHeight);
            row.anchoredPosition = new Vector2(0f, -index * (rowHeight + rowSpacing));

            Text text = CreateText(row);
            text.text = label;
            text.alignment = TextAnchor.UpperLeft;
            text.rectTransform.anchorMin = new Vector2(0f, 1f);
            text.rectTransform.anchorMax = new Vector2(1f, 1f);
            text.rectTransform.pivot = new Vector2(0f, 1f);
            text.rectTransform.sizeDelta = new Vector2(0f, labelHeight);
            text.rectTransform.anchoredPosition = Vector2.zero;

            // Cornice bianca: l'immagine bianca resta sotto e lo sfondo scuro e' rientrato di borderWidth.
            Image border = CreateImage(row, borderColor);
            border.rectTransform.anchorMin = new Vector2(0f, 0f);
            border.rectTransform.anchorMax = new Vector2(0f, 0f);
            border.rectTransform.pivot = new Vector2(0f, 0f);
            border.rectTransform.sizeDelta = new Vector2(barWidth, barHeight);
            border.rectTransform.anchoredPosition = Vector2.zero;

            Image background = CreateImage(border.rectTransform, backgroundColor);
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            background.rectTransform.offsetMin = new Vector2(borderWidth, borderWidth);
            background.rectTransform.offsetMax = new Vector2(-borderWidth, -borderWidth);

            Image fill = CreateImage(background.rectTransform, healthyColor);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;

            Text hp = CreateText(row);
            hp.alignment = TextAnchor.MiddleRight;
            hp.rectTransform.anchorMin = new Vector2(1f, 0f);
            hp.rectTransform.anchorMax = new Vector2(1f, 0f);
            hp.rectTransform.pivot = new Vector2(1f, 0f);
            hp.rectTransform.sizeDelta = new Vector2(hpTextWidth, barHeight);
            hp.rectTransform.anchoredPosition = Vector2.zero;

            Bar bar = new Bar();
            bar.Combatant = combatant;
            bar.Fill = fill.rectTransform;
            bar.FillImage = fill;
            bar.Label = text;
            bar.HpText = hp;
            bar.DisplayedHp = combatant.Hp;
            bar.Row = row;
            bar.Enemy = rightSide;
            _bars.Add(bar);
            _tracked.Add(combatant);
            if (rightSide) _enemyBars.Add(bar);
        }

        private void Refresh(Bar bar)
        {
            int maxHp = bar.Combatant.MaxHp;
            float speed = Mathf.Max(1f, hpAnimationSpeed);

            // Il valore mostrato raggiunge quello reale a poco a poco: barra e numero si muovono insieme.
            bar.DisplayedHp = Mathf.MoveTowards(bar.DisplayedHp, bar.Combatant.Hp, speed * Time.deltaTime);

            float ratio = maxHp > 0 ? Mathf.Clamp01(bar.DisplayedHp / maxHp) : 0f;

            bar.Fill.anchorMax = new Vector2(ratio, 1f);
            bar.Fill.offsetMin = Vector2.zero;
            bar.Fill.offsetMax = Vector2.zero;

            bar.HpText.text = Mathf.RoundToInt(bar.DisplayedHp) + "/" + maxHp;
            bar.FillImage.color = ratio <= criticalThreshold
                ? criticalColor
                : ratio <= warningThreshold
                    ? warningColor
                    : healthyColor;

            bool alive = bar.Combatant.IsAlive;
            bar.Label.color = alive ? labelColor : defeatedColor;
            bar.HpText.color = alive ? labelColor : defeatedColor;

            if (!bar.Depleted && bar.DisplayedHp <= 0f)
            {
                bar.Depleted = true;
                if (BarDepleted != null) BarDepleted(bar.Combatant);
            }
        }

        /// <summary>La dissolvenza e' finita: la barra del nemico esce a destra e le altre salgono.</summary>
        private void OnCombatantFaded(Combatant combatant)
        {
            if (combatant == null) return;

            for (int i = 0; i < _enemyBars.Count; i++)
            {
                Bar bar = _enemyBars[i];
                if (bar.Combatant != combatant || bar.Leaving || bar.Row == null) continue;

                bar.Leaving = true;
                bar.LeaveX = (_enemyPanel != null ? _enemyPanel.rect.width : barWidth) + marginX + barWidth;
                return;
            }
        }

        /// <summary>Allinea le barre: le nemiche salgono, quella uscita scorre via, l'attiva scivola verso il centro.</summary>
        private void UpdateLayout()
        {
            if (_bars.Count == 0) return;

            float step = labelHeight + barHeight + rowSpacing;
            float exitSeconds = Mathf.Max(0.01f, barExitSeconds);
            float moveSeconds = Mathf.Max(0.01f, barMoveSeconds);
            float shiftSeconds = Mathf.Max(0.01f, activeShiftSeconds);
            float shiftSpeed = Mathf.Abs(activeShiftX) / shiftSeconds;
            int enemyIndex = 0;

            for (int i = 0; i < _bars.Count; i++)
            {
                Bar bar = _bars[i];
                if (bar.Row == null) continue;

                Vector2 position = bar.Row.anchoredPosition;
                float targetX = 0f;
                float targetY = position.y;

                if (bar.Enemy)
                {
                    if (bar.Leaving)
                    {
                        targetX = bar.LeaveX;
                    }
                    else
                    {
                        targetY = -enemyIndex * step;
                        enemyIndex++;
                        if (bar.Combatant == _activeCombatant) targetX = -activeShiftX;
                    }
                }
                else if (bar.Combatant == _activeCombatant)
                {
                    targetX = activeShiftX;
                }

                float speedX = bar.Leaving ? (barWidth + marginX) / exitSeconds : shiftSpeed;
                position.x = Mathf.MoveTowards(position.x, targetX, speedX * Time.deltaTime);
                position.y = Mathf.MoveTowards(position.y, targetY, step * Time.deltaTime / moveSeconds);
                bar.Row.anchoredPosition = position;

                if (bar.Leaving && Mathf.Approximately(position.x, targetX))
                {
                    bar.Row.gameObject.SetActive(false);
                    bar.Row = null;
                }
            }
        }

        private Canvas CreateCanvas()
        {
            GameObject go = CreateUIObject("HealthBarsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));

            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            return canvas;
        }

        private Text CreateText(RectTransform parent)
        {
            GameObject go = CreateUIObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);

            Text text = go.GetComponent<Text>();
            text.font = labelFont;
            text.fontSize = fontSize;
            text.color = labelColor;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static Image CreateImage(RectTransform parent, Color color)
        {
            GameObject go = CreateUIObject("Image", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);

            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static GameObject CreateUIObject(string name, params System.Type[] components)
        {
            List<System.Type> types = new List<System.Type>();
            types.Add(typeof(RectTransform));
            if (components != null)
            {
                for (int i = 0; i < components.Length; i++)
                    if (components[i] != typeof(RectTransform)) types.Add(components[i]);
            }

            GameObject go = new GameObject(name, types.ToArray());
            go.layer = 5;
            return go;
        }
    }
}
