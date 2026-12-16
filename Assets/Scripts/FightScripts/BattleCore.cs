using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Rpg.Combat
{
    // =====================================================================
    // 1. STATISTICHE
    // =====================================================================

    public enum StatType
    {
        MaxHp,
        Attack,
        Defense,
        Speed
    }

    /// <summary>Statistiche "base" di un combattente, senza modificatori temporanei.</summary>
    [Serializable]
    public sealed class StatBlock
    {
        public int MaxHp = 100;
        public int Attack = 10;
        public int Defense = 5;
        public int Speed = 10;

        public StatBlock()
        {
        }

        public StatBlock(int maxHp, int attack, int defense, int speed)
        {
            MaxHp = maxHp;
            Attack = attack;
            Defense = defense;
            Speed = speed;
        }

        public int Get(StatType type)
        {
            switch (type)
            {
                case StatType.MaxHp: return MaxHp;
                case StatType.Attack: return Attack;
                case StatType.Defense: return Defense;
                default: return Speed;
            }
        }

        public StatBlock Clone()
        {
            return new StatBlock(MaxHp, Attack, Defense, Speed);
        }
    }

    /// <summary>Modificatore su una statistica: Flat viene sommato, Percent e' un moltiplicatore (0.3f = +30%).</summary>
    [Serializable]
    public sealed class StatModifier
    {
        public StatType Stat;
        public int Flat;
        public float Percent;

        public StatModifier(StatType stat, int flat, float percent)
        {
            Stat = stat;
            Flat = flat;
            Percent = percent;
        }
    }

    /// <summary>Buff/debuff con durata espressa in turni dell'attore che lo possiede.</summary>
    public sealed class StatusEffect
    {
        public string Name;
        public int RemainingTurns;
        public readonly List<StatModifier> Modifiers = new List<StatModifier>();

        public StatusEffect(string name, int turns)
        {
            Name = name;
            RemainingTurns = turns;
        }

        public StatusEffect Add(StatType stat, int flat, float percent)
        {
            Modifiers.Add(new StatModifier(stat, flat, percent));
            return this;
        }
    }

    // =====================================================================
    // 2. COMBATTENTE
    // =====================================================================

    /// <summary>
    /// Stato di un combattente. Classe C# pura: nessuna dipendenza da UnityEngine,
    /// cosi' la logica e' testabile e riutilizzabile (AI, simulazioni, editor tools).
    /// </summary>
    public sealed class Combatant
    {
        private readonly List<StatusEffect> _effects = new List<StatusEffect>();
        private readonly List<MoveDefinition> _moves = new List<MoveDefinition>();
        private readonly Dictionary<MoveDefinition, int> _cooldowns = new Dictionary<MoveDefinition, int>();

        public string Id { get; private set; }
        public string Name { get; private set; }
        public Team Team { get; private set; }
        public StatGrowth Growth { get; private set; }
        public int Level { get; private set; }
        public StatBlock BaseStats { get; private set; }
        public int Hp { get; private set; }

        public bool IsAlive { get { return Hp > 0; } }
        public IReadOnlyList<StatusEffect> Effects { get { return _effects; } }
        public IReadOnlyList<MoveDefinition> Moves { get { return _moves; } }

        /// <summary>Scatta una sola volta, quando la vita arriva a zero.</summary>
        public event Action<Combatant> Defeated;

        public Combatant(string id, string name, Team team, StatBlock stats)
            : this(id, name, team, stats, null, 1)
        {
        }

        public Combatant(string id, string name, Team team, StatBlock stats, StatGrowth growth, int level, IEnumerable<MoveDefinition> moves = null)
        {
            if (stats == null) throw new ArgumentNullException("stats");
            Id = id;
            Name = name;
            Team = team;
            Growth = growth != null ? growth : new StatGrowth(0, 0, 0, 0);

            // Il progresso e' solo della squadra del giocatore: i nemici restano al livello 1.
            Level = team == Team.Player && level > 1 ? level : 1;
            BaseStats = stats.Clone();

            for (int i = 1; i < Level; i++) ApplyGrowth();

            if (moves != null) _moves.AddRange(moves);
            if (_moves.Count == 0) _moves.Add(new MoveDefinition());

            Hp = GetStat(StatType.MaxHp);
        }

        /// <summary>Aumenta il livello e applica la crescita permanente dell'archetipo.</summary>
        public void LevelUp()
        {
            if (Team != Team.Player) return;

            int hpGain = Growth.MaxHp;
            Level++;
            ApplyGrowth();
            Hp = Math.Min(MaxHp, Hp + hpGain);
        }

        private void ApplyGrowth()
        {
            BaseStats.MaxHp += Growth.MaxHp;
            BaseStats.Attack += Growth.Attack;
            BaseStats.Defense += Growth.Defense;
            BaseStats.Speed += Growth.Speed;
        }

        /// <summary>Statistica effettiva: base + modificatori flat, poi modificatori percentuali moltiplicati tra loro.</summary>
        public int GetStat(StatType type)
        {
            int value = BaseStats.Get(type);
            int flat = 0;
            float multiplier = 1f;

            for (int i = 0; i < _effects.Count; i++)
            {
                StatusEffect effect = _effects[i];
                for (int m = 0; m < effect.Modifiers.Count; m++)
                {
                    StatModifier modifier = effect.Modifiers[m];
                    if (modifier.Stat != type) continue;
                    flat += modifier.Flat;
                    multiplier *= 1f + modifier.Percent;
                }
            }

            value += flat;
            value = (int)Math.Round(value * multiplier);
            return Math.Max(0, value);
        }

        public int MaxHp { get { return GetStat(StatType.MaxHp); } }
        public int Attack { get { return GetStat(StatType.Attack); } }
        public int Defense { get { return GetStat(StatType.Defense); } }
        public int Speed { get { return GetStat(StatType.Speed); } }

        /// <summary>Percentuale di vita residua (0..1), comoda per AI e UI.</summary>
        public float HpRatio
        {
            get
            {
                int max = MaxHp;
                return max <= 0 ? 0f : (float)Hp / max;
            }
        }

        public void ApplyDamage(int amount)
        {
            if (amount <= 0 || !IsAlive) return;

            Hp = Math.Max(0, Hp - amount);
            if (Hp > 0) return;

            _effects.Clear();
            if (Defeated != null) Defeated(this);
        }

        public void Heal(int amount)
        {
            if (amount <= 0 || !IsAlive) return;
            Hp = Math.Min(MaxHp, Hp + amount);
        }

        public void AddEffect(StatusEffect effect)
        {
            if (effect == null || !IsAlive) return;
            _effects.Add(effect);
        }

        /// <summary>Da chiamare all'inizio del turno dell'attore: consuma un turno di durata degli effetti.</summary>
        public void TickEffects()
        {
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                _effects[i].RemainingTurns--;
                if (_effects[i].RemainingTurns <= 0) _effects.RemoveAt(i);
            }
        }

        /// <summary>Turni che mancano prima di poter riusare la mossa (0 = pronta).</summary>
        public int GetCooldown(MoveDefinition move)
        {
            if (move == null) return 0;

            int remaining;
            return _cooldowns.TryGetValue(move, out remaining) ? remaining : 0;
        }

        public bool IsMoveReady(MoveDefinition move)
        {
            return move != null && GetCooldown(move) <= 0;
        }

        public void StartMoveCooldown(MoveDefinition move)
        {
            if (move == null || move.Cooldown <= 0) return;

            // Il tick avviene all'inizio del turno: +1 fa saltare esattamente i turni indicati.
            _cooldowns[move] = move.Cooldown + 1;
        }

        /// <summary>Da chiamare all'inizio del turno dell'attore: scala di un turno i cooldown.</summary>
        public void TickCooldowns()
        {
            if (_cooldowns.Count == 0) return;

            List<MoveDefinition> keys = new List<MoveDefinition>(_cooldowns.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                MoveDefinition move = keys[i];
                int remaining = _cooldowns[move] - 1;
                if (remaining <= 0) _cooldowns.Remove(move);
                else _cooldowns[move] = remaining;
            }
        }
    }

    // =====================================================================
    // 3. CONTESTO DELLA BATTAGLIA
    // =====================================================================

    /// <summary>
    /// Stato condiviso della battaglia: chi c'e' in campo, RNG deterministico e log.
    /// Passato a ogni azione, cosi' le azioni non conoscono la scena Unity.
    /// </summary>
    public sealed class BattleContext
    {
        private readonly List<Combatant> _combatants = new List<Combatant>();
        private readonly List<string> _log = new List<string>();

        public IReadOnlyList<Combatant> Combatants { get { return _combatants; } }
        public IReadOnlyList<string> Log { get { return _log; } }

        /// <summary>Passa un seed per rendere la battaglia riproducibile (test, replay, netcode).</summary>
        public Random Rng { get; private set; }

        public event Action<string> MessageAdded;

        public BattleContext(IEnumerable<Combatant> combatants, int seed = 0)
        {
            if (combatants != null) _combatants.AddRange(combatants);
            Rng = seed == 0 ? new Random() : new Random(seed);
        }

        public void AddLog(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            _log.Add(message);
            if (MessageAdded != null) MessageAdded(message);
        }

        public Combatant Find(string id)
        {
            for (int i = 0; i < _combatants.Count; i++)
                if (_combatants[i].Id == id) return _combatants[i];
            return null;
        }

        public List<Combatant> AliveEnemiesOf(Combatant actor)
        {
            return AliveWhere(actor, false);
        }

        public List<Combatant> AliveAlliesOf(Combatant actor)
        {
            return AliveWhere(actor, true);
        }

        /// <summary>Combattenti vivi della stessa squadra dell'attore (sameTeam) o della squadra opposta.</summary>
        private List<Combatant> AliveWhere(Combatant actor, bool sameTeam)
        {
            List<Combatant> result = new List<Combatant>();
            if (actor == null) return result;

            for (int i = 0; i < _combatants.Count; i++)
            {
                Combatant c = _combatants[i];
                if (!c.IsAlive) continue;
                if ((c.Team == actor.Team) != sameTeam) continue;
                result.Add(c);
            }

            return result;
        }

        public bool IsTeamAlive(Team team)
        {
            for (int i = 0; i < _combatants.Count; i++)
                if (_combatants[i].Team == team && _combatants[i].IsAlive) return true;
            return false;
        }
    }

    // =====================================================================
    // 4. AZIONI (Command)
    // =====================================================================

    /// <summary>
    /// Comando di gioco: player e AI producono lo stesso tipo di oggetto,
    /// quindi il motore non sa (e non deve sapere) chi ha deciso la mossa.
    /// </summary>
    public interface IBattleAction
    {
        string Name { get; }

        bool CanExecute(Combatant actor, BattleContext context);

        ActionResult Execute(Combatant actor, BattleContext context);
    }

    /// <summary>Esito di un'azione: messaggi da mostrare in log/UI.</summary>
    public sealed class ActionResult
    {
        public bool Success;
        public readonly List<string> Messages = new List<string>();

        public static ActionResult Ok(params string[] messages)
        {
            ActionResult result = new ActionResult();
            result.Success = true;
            if (messages != null) result.Messages.AddRange(messages);
            return result;
        }

        public static ActionResult Fail(string reason)
        {
            ActionResult result = new ActionResult();
            result.Success = false;
            if (!string.IsNullOrEmpty(reason)) result.Messages.Add(reason);
            return result;
        }
    }

    /// <summary>Formula del danno, identica per attacchi del giocatore e dell'AI.</summary>
    public static class DamageFormula
    {
        public const float CriticalChance = 0.125f;
        public const float CriticalMultiplier = 1.5f;

        public static int Compute(int attack, int movePower, int level, int defense, Random rng, out bool critical, float bonusCriticalChance = 0f)
        {
            float raw = ((attack * movePower * ((2f * level / 5f) + 2f)) / (23f * defense)) + 2;

            critical = rng != null && rng.NextDouble() < CriticalChance + bonusCriticalChance;
            if (critical) raw *= CriticalMultiplier;

            int damage = (int)Math.Round(raw);
            return damage < 1 ? 1 : damage;
        }
    }

    /// <summary>Attacco con una mossa: nome e potenza vengono dalla scelta del menu.</summary>
    public sealed class AttackAction : IBattleAction
    {
        public Combatant Target { get; private set; }
        public MoveDefinition Move { get; private set; }

        public string Name { get { return Move != null ? Move.Name : "Attacco"; } }

        public AttackAction(Combatant target, MoveDefinition move)
        {
            Target = target;
            Move = move;
        }

        /// <summary>La mossa agisce sulla squadra dell'attore invece che sugli avversari (anche Self).</summary>
        private bool IsAllyTarget
        {
            get { return Move != null && (Move.TargetTeam == MoveTargetTeam.Ally || Move.TargetScope == MoveTargetScope.Self); }
        }

        public bool CanExecute(Combatant actor, BattleContext context)
        {
            if (actor == null || !actor.IsAlive || Target == null || !Target.IsAlive) return false;
            if (Move != null && !actor.IsMoveReady(Move)) return false;
            if (Move != null && Move.TargetScope == MoveTargetScope.Self) return Target == actor;

            return IsAllyTarget ? Target.Team == actor.Team : Target.Team != actor.Team;
        }

        public ActionResult Execute(Combatant actor, BattleContext context)
        {
            if (!CanExecute(actor, context)) return ActionResult.Fail("Invalid target.");

            ActionResult result = ActionResult.Ok();
            bool effectActive = Move != null && RollEffectChance(context);
            bool critical = false;

            if (Move != null) result.Messages.Add(string.Format("{0} uses {1}.", actor.Name, Move.Name));

            if (Move != null && Move.Power > 0 && !IsAllyTarget)
            {
                float bonusCriticalChance = effectActive && Move.Effect == MoveEffect.CriticalChanceBonus
                    ? DamageFormula.CriticalChance * Move.EffectPercent / 100f
                    : 0f;
                int damage = DamageFormula.Compute(actor.Attack, Move.Power, actor.Level, Target.Defense, context.Rng, out critical, bonusCriticalChance);

                Target.ApplyDamage(damage);
            }

            List<string> effectMessages = new List<string>();
            if (effectActive) ApplyMoveEffect(actor, context, effectMessages);

            string detail = critical ? "Critical Hit!" : string.Empty;
            string effectText = string.Join(" ", effectMessages.ToArray());
            if (!string.IsNullOrEmpty(effectText))
                detail = string.IsNullOrEmpty(detail) ? effectText : detail + " " + effectText;
            if (!string.IsNullOrEmpty(detail)) result.Messages.Add(detail);

            if (Move != null && Move.Power > 0 && !IsAllyTarget && !Target.IsAlive)
                result.Messages.Add(string.Format("{0} is KO.", Target.Name));

            actor.StartMoveCooldown(Move);
            return result;
        }

        /// <summary>Tira la probabilita' di attivazione dell'effetto della mossa.</summary>
        private bool RollEffectChance(BattleContext context)
        {
            if (Move.Effect == MoveEffect.None) return false;
            if (Move.EffectChance >= 100) return true;
            if (Move.EffectChance <= 0) return false;

            return context.Rng != null && context.Rng.Next(100) < Move.EffectChance;
        }

        private void ApplyMoveEffect(Combatant actor, BattleContext context, List<string> messages)
        {
            List<Combatant> targets = ResolveTargets(actor, context);

            switch (Move.Effect)
            {
                case MoveEffect.LowerDefense:
                    ApplyStatEffect(targets, StatType.Defense, "DEF", messages);
                    return;

                case MoveEffect.LowerAttack:
                    ApplyStatEffect(targets, StatType.Attack, "ATK", messages);
                    return;

                case MoveEffect.PartySpeedUp:
                    ApplyStatEffect(targets, StatType.Speed, "SPD", messages);
                    return;

                case MoveEffect.PartyDefenseUp:
                    ApplyStatEffect(targets, StatType.Defense, "DEF", messages);
                    return;

                case MoveEffect.PartyAttackUp:
                case MoveEffect.AttackUp:
                    ApplyStatEffect(targets, StatType.Attack, "ATK", messages);
                    return;

                case MoveEffect.PartySpeedDown:
                case MoveEffect.SpeedDown:
                    ApplyStatEffect(targets, StatType.Speed, "SPD", messages);
                    return;

                case MoveEffect.PartyAttackDown:
                    ApplyStatEffect(targets, StatType.Attack, "ATK", messages);
                    return;

                case MoveEffect.PartyDefenseDown:
                    ApplyStatEffect(targets, StatType.Defense, "DEF", messages);
                    return;

                case MoveEffect.PartyHeal:
                    ApplyHeal(targets, messages);
                    return;
            }
        }

        /// <summary>Bersagli vivi: tutto il team scelto, oppure il solo Target.</summary>
        private List<Combatant> ResolveTargets(Combatant actor, BattleContext context)
        {
            if (Move.TargetScope == MoveTargetScope.Self)
                return new List<Combatant> { actor };  // Self: bersaglio e' solo chi usa la mossa

            if (Move.TargetScope == MoveTargetScope.WholeTeam)
                return IsAllyTarget ? context.AliveAlliesOf(actor) : context.AliveEnemiesOf(actor);

            List<Combatant> single = new List<Combatant>();
            if (Target != null && Target.IsAlive) single.Add(Target);
            return single;
        }

        private void ApplyStatEffect(List<Combatant> targets, StatType stat, string label, List<string> messages)
        {
            int applied = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                if (!targets[i].IsAlive) continue;
                targets[i].AddEffect(CreateStatEffect(stat, label));
                applied++;
            }

            if (applied == 0) return;

            messages.Add(string.Format("{0} {1} {2} for {3} turns.",
                TargetGroupName(targets), label, FormatPercent(Move.EffectPercent), Move.EffectTurns));
        }

        private string TargetGroupName(List<Combatant> targets)
        {
            if (targets.Count == 1) return targets[0].Name;
            return IsAllyTarget ? "all allies" : "all enemies";
        }

        private StatusEffect CreateStatEffect(StatType stat, string label)
        {
            // Il tick avviene all'inizio del turno: +1 fa durare l'effetto per i turni richiesti.
            StatusEffect effect = new StatusEffect(label + " " + FormatPercent(Move.EffectPercent), Move.EffectTurns + 1);
            effect.Add(stat, 0, Move.EffectPercent / 100f);
            return effect;
        }

        private void ApplyHeal(List<Combatant> targets, List<string> messages)
        {
            float ratio = Move.EffectPercent / 100f;
            messages.Add(string.Format("{0}% HP restored.", Move.EffectPercent));

            for (int i = 0; i < targets.Count; i++)
            {
                Combatant target = targets[i];
                if (!target.IsAlive) continue;

                int before = target.Hp;
                target.Heal((int)Math.Round(target.MaxHp * ratio));
                messages.Add(string.Format("{0} recovers {1} HP.", target.Name, target.Hp - before));
            }
        }

        private static string FormatPercent(int percent)
        {
            return (percent > 0 ? "+" : "") + percent + "%";
        }
    }

    /// <summary>Cura un alleato (anche se stesso): quantita' fissa.</summary>
    public sealed class HealAction : IBattleAction
    {
        public Combatant Target { get; private set; }
        public int Amount { get; private set; }

        public string Name { get { return "Heal"; } }

        public HealAction(Combatant target, int amount)
        {
            Target = target;
            Amount = amount;
        }

        public bool CanExecute(Combatant actor, BattleContext context)
        {
            return actor.IsAlive && Target != null && Target.IsAlive && Target.Team == actor.Team;
        }

        public ActionResult Execute(Combatant actor, BattleContext context)
        {
            if (!CanExecute(actor, context)) return ActionResult.Fail("Invalid target.");

            int healed = Math.Max(0, Math.Min(Amount, Target.MaxHp - Target.Hp));
            Target.Heal(Amount);
            return ActionResult.Ok(string.Format("{0} heals {1} for {2} HP.", actor.Name, Target.Name, healed));
        }
    }

    /// <summary>Difesa: raddoppia la difesa dell'attore fino al suo turno successivo.</summary>
    public sealed class DefendAction : IBattleAction
    {
        public string Name { get { return "Difesa"; } }

        public bool CanExecute(Combatant actor, BattleContext context)
        {
            return actor != null && actor.IsAlive;
        }

        public ActionResult Execute(Combatant actor, BattleContext context)
        {
            if (!CanExecute(actor, context)) return ActionResult.Fail("Azione non valida.");

            actor.AddEffect(new StatusEffect("Difesa", 1).Add(StatType.Defense, 0, 1f));
            return ActionResult.Ok(actor.Name + " si difende.");
        }
    }

    /// <summary>Passa il turno senza conseguenze: usato dall'AI quando non ha bersagli.</summary>
    public sealed class WaitAction : IBattleAction
    {
        public string Name { get { return "Wait"; } }

        public bool CanExecute(Combatant actor, BattleContext context)
        {
            return actor.IsAlive;
        }

        public ActionResult Execute(Combatant actor, BattleContext context)
        {
            return ActionResult.Ok(string.Format("{0} attende.", actor.Name));
        }
    }

    // =====================================================================
    // 5. ORDINE DEI TURNI
    // =====================================================================

    /// <summary>
    /// Strategia dell'ordine dei turni. Il resto del motore conosce solo questa classe:
    /// cambiare modello (round per velocita' o carica) non tocca azioni, AI o UI.
    /// </summary>
    public abstract class TurnScheduler
    {
        public abstract void Initialize(IReadOnlyList<Combatant> combatants);

        /// <summary>Prossimo attore, oppure null se non c'e' piu' nessuno che puo' agire.</summary>
        public abstract Combatant NextActor();

        /// <summary>Chiamato dal motore dopo l'esecuzione dell'azione (e gli effetti di fine turno).</summary>
        public abstract void OnTurnEnded(Combatant actor);

        /// <summary>Hook per meccaniche future di ritardo/interruzione. No-op negli scheduler a ordine fisso.</summary>
        public virtual void Delay(Combatant actor, float timeUnits)
        {
        }

        protected static bool AnyAlive(IReadOnlyList<Combatant> combatants, Team team)
        {
            for (int i = 0; i < combatants.Count; i++)
                if (combatants[i].Team == team && combatants[i].IsAlive) return true;
            return false;
        }
    }

    /// <summary>
    /// Un round per volta: tutti i combattenti vivi agiscono una sola volta.
    /// L'ordine si decide a ogni turno con la velocita' del momento: un cambio
    /// di velocita' cambia l'ordine dei combattenti che non hanno ancora agito
    /// in quel round. Chi ha gia' agito non torna a giocare nel round.
    /// </summary>
    public sealed class SpeedOrderScheduler : TurnScheduler
    {
        private readonly List<Combatant> _all = new List<Combatant>();
        private readonly HashSet<Combatant> _acted = new HashSet<Combatant>();
        private bool _initialized;

        public int Round { get; private set; }

        public override void Initialize(IReadOnlyList<Combatant> combatants)
        {
            _all.Clear();
            if (combatants != null) _all.AddRange(combatants);
            _acted.Clear();
            Round = 0;
            _initialized = true;
        }

        public override Combatant NextActor()
        {
            if (!_initialized) return null;

            while (true)
            {
                Combatant next = NextUnactedAlive();
                if (next != null)
                {
                    _acted.Add(next);
                    return next;
                }

                // Round finito: se una squadra e' stata spazzata via, la battaglia e' finita.
                if (!AnyAlive(_all, Team.Player) || !AnyAlive(_all, Team.Enemy)) return null;

                Round++;
                _acted.Clear();
            }
        }

        /// <summary>Il vivo piu' veloce che non ha ancora agito in questo round.</summary>
        private Combatant NextUnactedAlive()
        {
            Combatant best = null;
            for (int i = 0; i < _all.Count; i++)
            {
                Combatant candidate = _all[i];
                if (!candidate.IsAlive || _acted.Contains(candidate)) continue;
                if (best == null || CompareBySpeed(candidate, best) < 0) best = candidate;
            }

            return best;
        }

        public override void OnTurnEnded(Combatant actor)
        {
            // Nessuna operazione: l'attore e' gia' segnato in NextActor.
        }

        /// <summary>Piu' veloce prima; a parita' di velocita' l'Id minore (determinismo).</summary>
        private static int CompareBySpeed(Combatant a, Combatant b)
        {
            if (a.Speed != b.Speed) return b.Speed.CompareTo(a.Speed);
            return string.CompareOrdinal(a.Id, b.Id);
        }
    }

    /// <summary>
    /// Modello a carica (CT/ATB): ogni combattente accumula tempo in base alla velocita',
    /// chi si "ricarica" prima agisce. La velocita' diventa quindi frequenza di turni.
    /// </summary>
    public sealed class ChargeTimeScheduler : TurnScheduler
    {
        private readonly List<Combatant> _all = new List<Combatant>();
        private readonly Dictionary<Combatant, float> _timeToAct = new Dictionary<Combatant, float>();
        private bool _initialized;

        /// <summary>"Punti azione" necessari per agire: piu' alto = turni piu' diluiti nel tempo.</summary>
        public float ChargeThreshold { get; private set; }

        /// <summary>Tempo logico trascorso dall'inizio della battaglia.</summary>
        public float Clock { get; private set; }

        public ChargeTimeScheduler(float chargeThreshold = 100f)
        {
            if (chargeThreshold <= 0f) throw new ArgumentOutOfRangeException("chargeThreshold");
            ChargeThreshold = chargeThreshold;
        }

        public override void Initialize(IReadOnlyList<Combatant> combatants)
        {
            _all.Clear();
            _timeToAct.Clear();
            Clock = 0f;
            _initialized = true;

            if (combatants == null) return;
            for (int i = 0; i < combatants.Count; i++)
            {
                _all.Add(combatants[i]);
                _timeToAct[combatants[i]] = TimeForCharge(combatants[i]);
            }
        }

        public override Combatant NextActor()
        {
            if (!_initialized) return null;

            Combatant next = null;
            float best = float.MaxValue;

            for (int i = 0; i < _all.Count; i++)
            {
                Combatant c = _all[i];
                if (!c.IsAlive) continue;

                float time = _timeToAct[c];
                if (IsEarlier(time, c, best, next))
                {
                    next = c;
                    best = time;
                }
            }

            if (next == null) return null;

            // Avanza l'orologio fino al momento in cui il prescelto e' pronto.
            Clock += best;
            for (int i = 0; i < _all.Count; i++)
            {
                Combatant c = _all[i];
                if (!c.IsAlive) continue;
                float remaining = _timeToAct[c] - best;
                _timeToAct[c] = remaining < 0f ? 0f : remaining;
            }

            return next;
        }

        public override void OnTurnEnded(Combatant actor)
        {
            if (actor == null) return;
            // Ricalcolato qui: se nel frattempo ha subito haste/slow, il prossimo turno ne tiene conto.
            _timeToAct[actor] = TimeForCharge(actor);
        }

        /// <summary>Ritarda il prossimo turno dell'attore (interruzioni, stun, "slow").</summary>
        public override void Delay(Combatant actor, float timeUnits)
        {
            if (actor == null || !_timeToAct.ContainsKey(actor)) return;
            _timeToAct[actor] = Math.Max(0f, _timeToAct[actor] + timeUnits);
        }

        private float TimeForCharge(Combatant c)
        {
            int speed = c.Speed;
            if (speed < 1) speed = 1;
            return ChargeThreshold / speed;
        }

        /// <summary>Chi deve agire prima: tempo minore, a parita' il piu' veloce.</summary>
        private static bool IsEarlier(float time, Combatant candidate, float bestTime, Combatant best)
        {
            if (best == null) return true;
            if (time < bestTime - Epsilon) return true;
            return Math.Abs(time - bestTime) <= Epsilon && Prefer(candidate, best);
        }

        /// <summary>Parita' di tempo: agisce prima chi e' piu' veloce, poi l'Id minore (determinismo).</summary>
        private static bool Prefer(Combatant a, Combatant b)
        {
            if (a.Speed != b.Speed) return a.Speed > b.Speed;
            return string.CompareOrdinal(a.Id, b.Id) < 0;
        }

        private const float Epsilon = 0.0001f;
    }

    // =====================================================================
    // 6. MOTORE
    // =====================================================================

    public enum BattlePhase
    {
        NotStarted,
        AwaitingAction,
        Finished
    }

    /// <summary>
    /// Motore sincrono e deterministico: espone "di chi e' il turno" e "esegui questa azione".
    /// Non conosce Unity, animazioni o input: e' il livello che vuoi testare e riusare.
    /// </summary>
    public sealed class BattleSystem
    {
        public BattleContext Context { get; private set; }
        public TurnScheduler Scheduler { get; private set; }
        public Combatant CurrentActor { get; private set; }
        public BattlePhase Phase { get; private set; }

        /// <summary>Null in caso di pareggio (entrambe le squadre annientate).</summary>
        public Team? Winner { get; private set; }

        public int ActionsTaken { get; private set; }

        public event Action<Combatant> TurnStarted;
        public event Action<Combatant, IBattleAction, ActionResult> ActionResolved;
        public event Action<Team?> BattleEnded;

        public BattleSystem(BattleContext context, TurnScheduler scheduler)
        {
            if (context == null) throw new ArgumentNullException("context");
            if (scheduler == null) throw new ArgumentNullException("scheduler");
            Context = context;
            Scheduler = scheduler;
            Phase = BattlePhase.NotStarted;
        }

        /// <summary>Iscriviti agli eventi prima di chiamare Begin: il primo TurnStarted parte subito.</summary>
        public void Begin()
        {
            if (Phase != BattlePhase.NotStarted) throw new InvalidOperationException("La battaglia e' gia' iniziata.");
            Scheduler.Initialize(Context.Combatants);
            Phase = BattlePhase.AwaitingAction;
            AdvanceTurn();
        }

        /// <summary>
        /// Esegue l'azione per l'attore corrente e passa al turno successivo.
        /// Se l'azione non e' valida non consuma il turno: il giocatore puo' scegliere di nuovo.
        /// </summary>
        public ActionResult Submit(IBattleAction action)
        {
            if (Phase != BattlePhase.AwaitingAction) return ActionResult.Fail("Non e' il momento di agire.");
            if (action == null) return ActionResult.Fail("Nessuna azione scelta.");
            if (!action.CanExecute(CurrentActor, Context)) return ActionResult.Fail("Azione non valida.");

            ActionResult result = action.Execute(CurrentActor, Context);
            for (int i = 0; i < result.Messages.Count; i++) Context.AddLog(result.Messages[i]);

            if (ActionResolved != null) ActionResolved(CurrentActor, action, result);

            Scheduler.OnTurnEnded(CurrentActor);
            ActionsTaken++;

            if (CheckBattleEnd()) return result;
            AdvanceTurn();
            return result;
        }

        private void AdvanceTurn()
        {
            Combatant actor = Scheduler.NextActor();
            while (actor != null && !actor.IsAlive) actor = Scheduler.NextActor();

            if (actor == null)
            {
                if (!CheckBattleEnd()) EndBattle();
                return;
            }

            CurrentActor = actor;
            actor.TickEffects();
            actor.TickCooldowns();
            if (TurnStarted != null) TurnStarted(actor);
        }

        private bool CheckBattleEnd()
        {
            bool playersAlive = Context.IsTeamAlive(Team.Player);
            bool enemiesAlive = Context.IsTeamAlive(Team.Enemy);
            if (playersAlive && enemiesAlive) return false;

            Winner = playersAlive ? Team.Player : (enemiesAlive ? Team.Enemy : (Team?)null);
            EndBattle();
            return true;
        }

        private void EndBattle()
        {
            if (Phase == BattlePhase.Finished) return;
            Phase = BattlePhase.Finished;
            CurrentActor = null;
            if (BattleEnded != null) BattleEnded(Winner);
        }
    }

    // =====================================================================
    // 7. CHI DECIDE LA MOSSA (player o AI) E LOOP DI GIOCO
    // =====================================================================

    /// <summary>
    /// Chi decide la mossa: player o AI. Entrambi restituiscono un IBattleAction,
    /// cosi' il motore e' identico nei due casi.
    /// </summary>
    public interface ITurnController
    {
        Task<IBattleAction> ChooseActionAsync(Combatant actor, BattleContext context);
    }

    /// <summary>
    /// Adattatore per il giocatore: il menu completa il Task con l'azione scelta.
    /// Il core resta senza dipendenze da Unity.
    /// </summary>
    public sealed class PlayerTurnController : ITurnController
    {
        private readonly Func<Combatant, BattleContext, Task<IBattleAction>> _requestInput;

        public PlayerTurnController(Func<Combatant, BattleContext, Task<IBattleAction>> requestInput)
        {
            if (requestInput == null) throw new ArgumentNullException("requestInput");
            _requestInput = requestInput;
        }

        public Task<IBattleAction> ChooseActionAsync(Combatant actor, BattleContext context)
        {
            return _requestInput(actor, context);
        }
    }

    /// <summary>AI minima: attacca un bersaglio a caso con una mossa pronta. Non cura da sola.</summary>
    public sealed class RandomAiController : ITurnController
    {
        public Task<IBattleAction> ChooseActionAsync(Combatant actor, BattleContext context)
        {
            List<MoveDefinition> ready = new List<MoveDefinition>();
            for (int i = 0; i < actor.Moves.Count; i++)
            {
                MoveDefinition candidate = actor.Moves[i];
                if (actor.IsMoveReady(candidate)) ready.Add(candidate);
            }

            if (ready.Count == 0) return Task.FromResult<IBattleAction>(new WaitAction());

            MoveDefinition move = ready[context.Rng.Next(ready.Count)];
            if (move.TargetScope == MoveTargetScope.Self)
                return Task.FromResult<IBattleAction>(new AttackAction(actor, move));

            List<Combatant> targets = move.TargetTeam == MoveTargetTeam.Ally
                ? context.AliveAlliesOf(actor)
                : context.AliveEnemiesOf(actor);

            if (targets.Count == 0) return Task.FromResult<IBattleAction>(new WaitAction());

            Combatant target = targets[context.Rng.Next(targets.Count)];
            return Task.FromResult<IBattleAction>(new AttackAction(target, move));
        }
    }

    /// <summary>
    /// Il loop: chiedi l'azione al controller giusto, eseguila nel motore, lascia che
    /// la presentazione (animazioni, attese) giri prima del turno successivo.
    /// Tenerlo separato dal BattleSystem permette di testare la logica senza async.
    /// </summary>
    public sealed class BattleLoop
    {
        private readonly BattleSystem _battle;
        private readonly ITurnController _playerController;
        private readonly ITurnController _enemyController;
        private readonly Func<ActionResult, Task> _presentation;

        public BattleLoop(
            BattleSystem battle,
            ITurnController playerController,
            ITurnController enemyController,
            Func<ActionResult, Task> presentation = null)
        {
            if (battle == null) throw new ArgumentNullException("battle");
            if (playerController == null) throw new ArgumentNullException("playerController");
            if (enemyController == null) throw new ArgumentNullException("enemyController");

            _battle = battle;
            _playerController = playerController;
            _enemyController = enemyController;
            _presentation = presentation;
        }

        public async Task<Team?> RunAsync()
        {
            _battle.Begin();

            while (_battle.Phase != BattlePhase.Finished)
            {
                Combatant actor = _battle.CurrentActor;
                if (actor == null) break;

                ITurnController controller = actor.Team == Team.Player ? _playerController : _enemyController;

                IBattleAction action = await controller.ChooseActionAsync(actor, _battle.Context);
                if (action == null) action = new WaitAction();

                ActionResult result = _battle.Submit(action);
                if (!result.Success)
                {
                    // La scelta non era valida: non bloccare il loop, ma salta il turno.
                    _battle.Context.AddLog("Azione rifiutata, turno saltato.");
                    if (_battle.Phase == BattlePhase.Finished) break;
                    result = _battle.Submit(new WaitAction());
                }

                if (_presentation != null) await _presentation(result);
            }

            return _battle.Winner;
        }
    }
}
