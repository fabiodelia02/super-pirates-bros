using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Combat
{
    /// <summary>Dati serializzabili dal Inspector: alternativa alle liste quando non vuoi usare i cubi.</summary>
    [Serializable]
    public sealed class CombatantSetup
    {
        public string Name = "Eroe";
        public StatGrowth Growth = new StatGrowth(0, 0, 0, 0);
        public int Level = 1;
        public int MaxHp = 100;
        public int Attack = 12;
        public int Defense = 5;
        public int Speed = 10;
        public List<MoveDefinition> Moves = new List<MoveDefinition>();
    }

    /// <summary>
    /// Ponte tra Unity e il motore: costruisce la battaglia e gestisce l'input del player
    /// tramite TaskCompletionSource, che il menu completa alla pressione di Invio.
    /// I dati arrivano dai cubi con PlayerBehavior, oppure dalle liste dell'Inspector.
    /// </summary>
    public class BattleRunner : MonoBehaviour
    {
        [Header("Origine dei combattenti")]
        [Tooltip("Attivo: legge i dati dai cubi con PlayerBehavior presenti in scena. Spento: usa le due liste qui sotto.")]
        public bool buildFromSceneCubes = true;

        [Header("Squadra (usata solo se buildFromSceneCubes e' spento)")]
        public List<CombatantSetup> Party = new List<CombatantSetup>();

        [Header("Nemici (usata solo se buildFromSceneCubes e' spento)")]
        public List<CombatantSetup> Enemies = new List<CombatantSetup>();

        [Header("Ordine dei turni")]
        [Tooltip("Attivo: iniziativa a carica. Spento: un round dal piu' veloce al piu' lento, un'azione per combattente.")]
        public bool useChargeTimeInitiative = false;

        [Tooltip("Punti azione necessari per agire (solo con iniziativa a carica).")]
        public float chargeThreshold = 100f;

        [Header("Presentazione")]
        [Tooltip("Il componente sul Text dei messaggi. Vuoto: i messaggi restano solo in Console e la battaglia non aspetta nessuno.")]
        public BattleMessageManager messageView;

        [Tooltip("Effetti sonori del menu: usato anche per il suono delle mosse. Vuoto: lo cerca su questo oggetto.")]
        public BattleSfx sfx;

        [Tooltip("Secondi tra la scelta del bersaglio e l'esecuzione della mossa: in quel momento parte il suono e scende la barra.")]
        public float moveDelay = 1f;

        [Header("Fine battaglia")]
        [Tooltip("Se vince la squadra del giocatore, torna alla worldmap dopo il messaggio di vittoria.")]
        public bool returnToWorldMapOnVictory = true;

        [Tooltip("Nome esatto della scena della worldmap, come scritto in File > Build Settings.")]
        public string worldMapSceneName = "WorldMap";

        [Tooltip("Secondi in cui il messaggio di vittoria resta a schermo prima del cambio scena.")]
        public float victoryMessageSeconds = 3f;

        [Header("Baule di vittoria")]
        [Tooltip("Oggetto 3D del baule piazzato in scena. Vuoto: cerca un oggetto chiamato 'Chest'.")]
        public Transform victoryChest;

        [Tooltip("Nome esatto dell'oggetto del baule cercato in scena quando 'Victory Chest' e' vuoto.")]
        public string victoryChestName = "Chest";

        [Tooltip("Nome dello stato Animator da riprodurre. Vuoto: usa lo stato predefinito.")]
        public string chestAnimationState = "";

        [Tooltip("Secondi di attesa se il baule non ha un'animazione.")]
        public float chestFallbackSeconds = 0.8f;

        public BattleSystem Battle { get; private set; }
        public Team? Winner { get; private set; }
        public bool IsRunning { get; private set; }

        public event Action<string> LogAdded;
        public event Action<Combatant> TurnChanged;

        /// <summary>Scatta quando il turno inizia davvero: dopo i messaggi dell'azione precedente.</summary>
        public event Action<Combatant> TurnPresented;
        public event Action<Team?> BattleFinished;

        /// <summary>Scatta quando il motore e' pronto, prima del primo turno: la UI si aggancia qui.</summary>
        public event Action<BattleSystem> BattleCreated;

        private readonly Dictionary<Combatant, CharacterAnimator> _animators = new Dictionary<Combatant, CharacterAnimator>();
        private readonly Dictionary<Combatant, GameObject> _bodies = new Dictionary<Combatant, GameObject>();
        private Transform _chest;

        private TaskCompletionSource<IBattleAction> _pendingPlayerAction;
        private string _earlyUseMessage;
        private Combatant _pendingPresentedActor;

        private void Awake()
        {
            if (sfx == null) sfx = GetComponent<BattleSfx>();

            _chest = FindChest();
            if (_chest != null)
            {
                Animator[] animators = _chest.GetComponentsInChildren<Animator>(true);
                for (int i = 0; i < animators.Length; i++) animators[i].enabled = false;
                if (_chest.gameObject.activeSelf) _chest.gameObject.SetActive(false);
            }
            else Debug.Log("[Battle] Nessun oggetto '" + victoryChestName + "' in scena: nessun baule a fine fight.");
        }

        private void Start()
        {
            if (messageView == null) Debug.LogWarning("[Battle] 'Message View' vuoto: i messaggi restano solo in Console e la battaglia non aspetta nessuno.");

            StartCoroutine(BeginWhenIntroDone());
        }

        private IEnumerator BeginWhenIntroDone()
        {
            while (BattleIntro.Blocking) yield return null;
            BeginBattle();
        }

        /// <summary>Punto di ingresso (Start o bottone UI). async void solo qui, al confine con il motore.</summary>
        public async void BeginBattle()
        {
            if (IsRunning) return;

            List<Combatant> combatants = BuildCombatants();
            if (combatants.Count == 0)
            {
                Debug.LogWarning("[Battle] Nessun combattente: metti PlayerBehavior sui cubi oppure riempi le liste del BattleRunner.");
                return;
            }

            if (!HasTeam(combatants, Team.Player) || !HasTeam(combatants, Team.Enemy))
            {
                Debug.LogWarning("[Battle] Servono combattenti sia Player sia Enemy: controlla il campo Team dei cubi.");
                return;
            }

            IsRunning = true;
            _pendingPlayerAction = null;
            _earlyUseMessage = null;
            _pendingPresentedActor = null;

            try
            {
                Winner = await RunAsync(combatants);
                Debug.Log("Battaglia conclusa. Vincitore: " + (Winner.HasValue ? Winner.ToString() : "pareggio"));

                await AnnounceOutcomeAsync();

                if (Winner == Team.Player && returnToWorldMapOnVictory) StartCoroutine(ReturnToWorldMap());
                else if (Winner != Team.Player) ShowDefeatMenu();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                IsRunning = false;
            }
        }

        private void ShowDefeatMenu()
        {
            DefeatMenu menu = FindAnyObjectByType<DefeatMenu>();
            if (menu == null) menu = new GameObject("DefeatMenu").AddComponent<DefeatMenu>();
            menu.Show();
        }

        private async Task<Team?> RunAsync(List<Combatant> combatants)
        {
            BattleContext context = new BattleContext(combatants);
            context.MessageAdded += OnMessage;

            TurnScheduler scheduler = useChargeTimeInitiative
                ? (TurnScheduler)new ChargeTimeScheduler(chargeThreshold)
                : new SpeedOrderScheduler();

            Battle = new BattleSystem(context, scheduler);
            Battle.TurnStarted += actor =>
            {
                PlayIdle(actor);
                if (TurnChanged != null) TurnChanged(actor);

                // Lo scorrimento del turno parte solo quando i messaggi dell'azione precedente sono finiti.
                if (messageView == null || !messageView.IsShowing)
                {
                    if (TurnPresented != null) TurnPresented(actor);
                }
                else
                {
                    _pendingPresentedActor = actor;
                }
            };
            Battle.ActionResolved += OnActionResolved;
            Battle.BattleEnded += winner => { if (BattleFinished != null) BattleFinished(winner); };

            if (BattleCreated != null) BattleCreated(Battle);

            ITurnController playerController = new PlayerTurnController(RequestPlayerActionAsync);
            ITurnController enemyController = new DelayedController(this, new RandomAiController());

            BattleLoop loop = new BattleLoop(Battle, playerController, enemyController, PresentResultAsync);
            return await loop.RunAsync();
        }

        /// <summary>Oggetto di scena del combattente (quello con PlayerBehavior), se esiste.</summary>
        public GameObject BodyOf(Combatant combatant)
        {
            if (combatant == null) return null;

            GameObject body;
            return _bodies.TryGetValue(combatant, out body) ? body : null;
        }

        private List<Combatant> BuildCombatants()
        {
            _animators.Clear();
            _bodies.Clear();

            if (buildFromSceneCubes)
            {
                List<Combatant> fromScene = BuildFromScene();
                if (fromScene.Count > 0) return fromScene;
                Debug.LogWarning("[Battle] Nessun PlayerBehavior attivo in scena: uso le liste dell'Inspector.");
            }

            return BuildFromLists();
        }

        /// <summary>Un Combatant per ogni cubo con PlayerBehavior, ordinati per Id (p0, p1, p2, e0).</summary>
        private List<Combatant> BuildFromScene()
        {
            PlayerBehavior[] found = FindObjectsByType<PlayerBehavior>();
            List<PlayerBehavior> cubes = new List<PlayerBehavior>(found);
            cubes.Sort(CompareById);

            List<Combatant> combatants = new List<Combatant>(cubes.Count);
            HashSet<string> usedIds = new HashSet<string>();

            for (int i = 0; i < cubes.Count; i++)
            {
                PlayerBehavior cube = cubes[i];

                // Id ripetuti (es. tutti lasciati a "p0") romperebbero la ricerca per id: li rendo unici.
                string id = cube.Id;
                if (string.IsNullOrEmpty(id) || usedIds.Contains(id)) id = cube.Id + "_" + i;
                usedIds.Add(id);

                StatBlock stats = new StatBlock(cube.MaxHp, cube.Attack, cube.Defense, cube.Speed);
                int level = cube.Team == Team.Player ? CharacterProgression.LoadLevel(id, cube.Level) : cube.Level;
                Combatant combatant = new Combatant(id, cube.DisplayName, cube.Team, stats, cube.Growth, level, cube.Moves);
                combatants.Add(combatant);

                Knockdown knockdown = cube.GetComponent<Knockdown>();
                if (knockdown == null) knockdown = cube.gameObject.AddComponent<Knockdown>();
                knockdown.Bind(combatant);

                DefeatFade fade = cube.GetComponent<DefeatFade>();
                if (fade != null) fade.Bind(combatant);

                _bodies[combatant] = cube.gameObject;

                CharacterAnimator characterAnimator = cube.GetComponent<CharacterAnimator>();
                if (characterAnimator != null) _animators[combatant] = characterAnimator;
            }

            return combatants;
        }

        private static bool HasTeam(List<Combatant> combatants, Team team)
        {
            for (int i = 0; i < combatants.Count; i++)
                if (combatants[i].Team == team) return true;
            return false;
        }

        private static int CompareById(PlayerBehavior a, PlayerBehavior b)
        {
            return string.CompareOrdinal(a.Id, b.Id);
        }

        private void PlayIdle(Combatant actor)
        {
            if (actor == null) return;

            CharacterAnimator animator;
            if (_animators.TryGetValue(actor, out animator) && animator != null) animator.PlayIdle();
        }

        private void OnActionResolved(Combatant actor, IBattleAction action, ActionResult result)
        {
            _earlyUseMessage = null;
            if (actor == null) return;

            AttackAction attack = action as AttackAction;
            if (attack == null || attack.Move == null || !result.Success) return;

            if (attack.Move.Sfx != null && sfx != null) sfx.PlayMove(attack.Move.Sfx);

            ShakeHitTargets(actor, attack);  // barcollamento del bersaglio insieme a suono e barra

            CharacterAnimator animator;
            if (_animators.TryGetValue(actor, out animator) && animator != null)
                animator.PlayMove(MoveIndex(actor, attack.Move));
        }

        /// <summary>Fa barcollare i bersagli colpiti: il solo Target, oppure tutto il team nemico.</summary>
        private void ShakeHitTargets(Combatant actor, AttackAction attack)
        {
            if (attack.Move.Power <= 0 || attack.Move.TargetTeam == MoveTargetTeam.Ally || attack.Move.TargetScope == MoveTargetScope.Self) return;  // cura e effetti non fanno male
            if (Battle == null || Battle.Context == null) return;

            if (attack.Move.TargetScope == MoveTargetScope.WholeTeam)
            {
                IReadOnlyList<Combatant> enemies = Battle.Context.AliveEnemiesOf(actor);
                for (int i = 0; i < enemies.Count; i++) ShakeBody(enemies[i]);
                return;
            }

            ShakeBody(attack.Target);
        }

        private void ShakeBody(Combatant combatant)
        {
            GameObject body = BodyOf(combatant);
            if (body == null || !body.activeInHierarchy) return;

            HitShake shake = body.GetComponent<HitShake>();
            if (shake == null) shake = body.AddComponent<HitShake>();
            shake.Shake();
        }

        private static int MoveIndex(Combatant actor, MoveDefinition move)
        {
            for (int i = 0; i < actor.Moves.Count; i++)
                if (actor.Moves[i] == move) return i;
            return -1;
        }

        private List<Combatant> BuildFromLists()
        {
            List<Combatant> combatants = new List<Combatant>();

            for (int i = 0; i < Party.Count; i++)
                combatants.Add(Build(Party[i], "p" + i, Team.Player));

            for (int i = 0; i < Enemies.Count; i++)
                combatants.Add(Build(Enemies[i], "e" + i, Team.Enemy));

            return combatants;
        }

        private static Combatant Build(CombatantSetup setup, string id, Team team)
        {
            StatBlock stats = new StatBlock(setup.MaxHp, setup.Attack, setup.Defense, setup.Speed);
            int level = team == Team.Player ? CharacterProgression.LoadLevel(id, setup.Level) : setup.Level;
            return new Combatant(id, setup.Name, team, stats, setup.Growth, level, setup.Moves);
        }

        /// <summary>Richiesta di input: il menu mostra le caselle e chiama SubmitPlayerAction.</summary>
        private Task<IBattleAction> RequestPlayerActionAsync(Combatant actor, BattleContext context)
        {
            _pendingPlayerAction = new TaskCompletionSource<IBattleAction>();
            return _pendingPlayerAction.Task;
        }

        /// <summary>Consegna l'azione scelta dal menu. Falso se il motore non sta aspettando input.</summary>
        public bool SubmitPlayerAction(IBattleAction action)
        {
            if (action == null) return false;
            if (_pendingPlayerAction == null || _pendingPlayerAction.Task.IsCompleted) return false;

            TaskCompletionSource<IBattleAction> pending = _pendingPlayerAction;
            _pendingPlayerAction = null;

            float delay = action is AttackAction ? Mathf.Max(0f, moveDelay) : 0f;
            if (delay <= 0f || !isActiveAndEnabled)
            {
                pending.SetResult(action);
                return true;
            }

            AnnounceUseEarly(action);
            StartCoroutine(DeliverAfterDelay(pending, action, delay));
            return true;
        }

        /// <summary>Mostra subito il messaggio "X uses Y." prima del ritardo (giocatore alla scelta del bersaglio, nemico appena scelta la mossa).</summary>
        private void AnnounceUseEarly(IBattleAction action)
        {
            AttackAction attack = action as AttackAction;
            if (attack == null || attack.Move == null || Battle == null) return;

            Combatant actor = Battle.CurrentActor;
            if (actor == null || !attack.CanExecute(actor, Battle.Context)) return;

            _earlyUseMessage = string.Format("{0} uses {1}.", actor.Name, attack.Move.Name);
            Publish(_earlyUseMessage);
        }

        private static IEnumerator DeliverAfterDelay(TaskCompletionSource<IBattleAction> pending, IBattleAction action, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!pending.Task.IsCompleted) pending.SetResult(action);
        }

        /// <summary>Nemico: annuncia la mossa e aspetta moveDelay prima di eseguirla, come fa il menu del giocatore.</summary>
        private sealed class DelayedController : ITurnController
        {
            private readonly BattleRunner _runner;
            private readonly ITurnController _inner;

            public DelayedController(BattleRunner runner, ITurnController inner)
            {
                _runner = runner;
                _inner = inner;
            }

            public async Task<IBattleAction> ChooseActionAsync(Combatant actor, BattleContext context)
            {
                IBattleAction action = await _inner.ChooseActionAsync(actor, context);
                if (action is AttackAction) await _runner.AnnounceAndWaitAsync(action);
                return action;
            }
        }

        /// <summary>Mostra subito "X uses Y." e aspetta moveDelay: suono, animazione e barra partono dopo.</summary>
        private async Task AnnounceAndWaitAsync(IBattleAction action)
        {
            float delay = Mathf.Max(0f, moveDelay);
            if (delay <= 0f || !isActiveAndEnabled) return;

            AnnounceUseEarly(action);
            await WaitSeconds(delay);
        }

        private Task WaitSeconds(float seconds)
        {
            TaskCompletionSource<bool> done = new TaskCompletionSource<bool>();
            StartCoroutine(WaitSecondsRoutine(seconds, done));
            return done.Task;
        }

        private static IEnumerator WaitSecondsRoutine(float seconds, TaskCompletionSource<bool> done)
        {
            yield return new WaitForSeconds(seconds);
            done.SetResult(true);
        }

        /// <summary>
        /// Lascia finire la dissolvenza dei sconfitti, poi mostra l'esito e aspetta che sia stato letto.
        /// </summary>
        private async Task AnnounceOutcomeAsync()
        {
            while (DefeatFade.AnyRunning) await Task.Yield();

            if (!Winner.HasValue) return;

            if (Winner.Value == Team.Player)
            {
                await PlayChestAsync();

                if (messageView == null) return;
                await ShowLevelUpsAsync();
                await messageView.ShowForSecondsAsync("Victory!", victoryMessageSeconds);
            }
            else if (messageView != null)
            {
                messageView.Enqueue("Defeat...");
                await messageView.WaitUntilIdleAsync();
            }
        }

        private Transform FindChest()
        {
            if (victoryChest != null) return victoryChest;
            if (string.IsNullOrEmpty(victoryChestName)) return null;

            Scene scene = SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] all = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < all.Length; j++)
                    if (string.Equals(all[j].name, victoryChestName, StringComparison.OrdinalIgnoreCase)) return all[j];
            }
            return null;
        }

        /// <summary>Attiva il baule nel punto in scena, riproduce l'animazione e aspetta la fine.</summary>
        private async Task PlayChestAsync()
        {
            if (_chest == null) return;
            _chest.gameObject.SetActive(true);

            float duration = chestFallbackSeconds;

            Animator animator = _chest.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.enabled = true;
                animator.Rebind();
                animator.Update(0f);

                if (!string.IsNullOrEmpty(chestAnimationState))
                {
                    int stateHash = Animator.StringToHash(chestAnimationState);
                    if (animator.HasState(0, stateHash)) animator.Play(stateHash, 0, 0f);
                    else Debug.LogWarning("[Battle] Stato Animator del baule non trovato: " + chestAnimationState);
                }
                else
                {
                    // Riparte sempre dall'inizio dello stato predefinito, anche se l'Animator era gia' passato da li'.
                    AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
                    if (current.fullPathHash != 0) animator.Play(current.fullPathHash, 0, 0f);
                }

                animator.Update(0f);
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                float length = info.length;
                float speed = info.speed > 0.0001f ? info.speed : 1f;
                if (length > 0f) duration = length / speed;
                else
                {
                    AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
                    for (int i = 0; i < clips.Length; i++)
                    {
                        if (clips[i] != null) duration = Mathf.Max(duration, clips[i].length);
                    }
                }
            }
            else
            {
                Animation animation = _chest.GetComponentInChildren<Animation>(true);
                if (animation != null)
                {
                    AnimationClip clip = animation.clip;
                    if (clip == null)
                    {
                        foreach (AnimationState state in animation)
                        {
                            if (state != null && state.clip != null) { clip = state.clip; break; }
                        }
                    }
                    if (clip != null)
                    {
                        animation.Play(clip.name);
                        duration = clip.length;
                    }
                }
            }

            Debug.Log("[Battle] Baule di vittoria: animazione per " + duration + " secondi.");
            if (duration > 0f) await WaitSeconds(duration);
        }

        /// <summary>Un livello per ogni personaggio della squadra, con il messaggio degli aumenti.</summary>
        private async Task ShowLevelUpsAsync()
        {
            if (Battle == null) return;

            IReadOnlyList<Combatant> combatants = Battle.Context.Combatants;
            bool victoryStarted = false;

            for (int i = 0; i < combatants.Count; i++)
            {
                Combatant combatant = combatants[i];
                if (combatant.Team != Team.Player) continue;

                StatGrowth growth = combatant.Growth;
                combatant.LevelUp();
                CharacterProgression.SaveLevel(combatant.Id, combatant.Level);

                string message = string.Format(
                    "{0} reaches level {1}!   +{2} HP    +{3} ATK    +{4} DEF    +{5} SPD",
                    combatant.Name, combatant.Level, growth.MaxHp, growth.Attack, growth.Defense, growth.Speed);

                Task messageTask = messageView.ShowAsync(message);

                if (!victoryStarted)
                {
                    victoryStarted = true;
                    if (BattleMusic.Instance != null) BattleMusic.Instance.PlayVictory();
                }

                await messageTask;
            }
        }

        /// <summary>
        /// Dopo ogni azione: aspetta che il riquadro dei messaggi abbia finito davvero
        /// (coda e dissolvenze comprese), poi il loop passa al personaggio successivo.
        /// L'attesa e' sullo stato del riquadro, non su un tempo stimato: menu e messaggi
        /// si scambiano senza sovrapposizioni anche cambiando 'Visible Seconds' nell'Inspector.
        /// </summary>
        private async Task PresentResultAsync(ActionResult result)
        {
            await Task.Yield();
            if (messageView == null) return;

            await messageView.WaitUntilIdleAsync();

            if (_pendingPresentedActor != null)
            {
                Combatant actor = _pendingPresentedActor;
                _pendingPresentedActor = null;
                if (TurnPresented != null) TurnPresented(actor);
            }
        }

        /// <summary>Chiamato quando il messaggio di vittoria e' finito: pannello nero e poi carica la worldmap.</summary>
        private IEnumerator ReturnToWorldMap()
        {
            if (string.IsNullOrEmpty(worldMapSceneName))
            {
                Debug.LogWarning("[Battle] Vittoria, ma 'World Map Scene Name' e' vuoto: nessun cambio scena.");
                yield break;
            }

            if (BattleMusic.Instance != null) BattleMusic.Instance.FadeOut(0.45f);

            BattleIntro intro = BattleIntro.Instance;
            if (intro != null) yield return intro.SlideIn();

            Debug.Log("[Battle] Ritorno alla worldmap: " + worldMapSceneName);
            SceneManager.LoadScene(worldMapSceneName);
        }

        private void OnMessage(string message)
        {
            if (_earlyUseMessage != null && message == _earlyUseMessage)
            {
                _earlyUseMessage = null;
                return;
            }

            Publish(message);
        }

        private void Publish(string message)
        {
            Debug.Log("[Battle] " + message);
            if (LogAdded != null) LogAdded(message);
        }
    }
}
