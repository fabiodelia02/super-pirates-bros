using System;
using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>Incrementi permanenti applicati a ogni passaggio di livello.</summary>
    [Serializable]
    public sealed class StatGrowth
    {
        public int MaxHp;
        public int Attack;
        public int Defense;
        public int Speed;

        public StatGrowth()
        {
        }

        public StatGrowth(int maxHp, int attack, int defense, int speed)
        {
            MaxHp = maxHp;
            Attack = attack;
            Defense = defense;
            Speed = speed;
        }
    }

    /// <summary>Effetto applicato da una mossa, oltre al danno.</summary>
    public enum MoveEffect
    {
        None,
        CriticalChanceBonus,
        LowerDefense,
        PartySpeedUp,
        LowerAttack,
        PartyDefenseUp,
        PartyAttackUp,
        PartyHeal,
        PartySpeedDown,
        PartyAttackDown,
        PartyDefenseDown,
        SpeedDown,
        AttackUp
    }

    /// <summary>Squadra su cui la mossa applica danno ed effetti.</summary>
    public enum MoveTargetTeam
    {
        Enemy,
        Ally
    }

    /// <summary>Quanti bersagli della squadra scelta coinvolge la mossa.</summary>
    public enum MoveTargetScope
    {
        SingleTarget,
        WholeTeam,
        Self
    }

    /// <summary>Progressione permanente tra le scene: salva in PlayerPrefs il livello raggiunto da ogni personaggio.</summary>
    public static class CharacterProgression
    {
        private const string LevelKeyPrefix = "progression.level.";
        private const string IdsKey = "progression.ids";
        private static readonly string[] LegacyIds = { "1", "2", "3", "p0", "p1", "p2" };

        /// <summary>Livello salvato per l'id, oppure quello di scena se non esiste un salvataggio.</summary>
        public static int LoadLevel(string id, int fallbackLevel)
        {
            int fallback = Math.Max(1, fallbackLevel);
            if (string.IsNullOrEmpty(id)) return fallback;

            int saved = PlayerPrefs.GetInt(LevelKeyPrefix + id, 0);
            return saved > 0 ? saved : fallback;
        }

        /// <summary>Salva il livello raggiunto, cosi' le fight successive ripartono da li' e i bonus restano.</summary>
        public static void SaveLevel(string id, int level)
        {
            if (string.IsNullOrEmpty(id)) return;
            PlayerPrefs.SetInt(LevelKeyPrefix + id, Math.Max(1, level));
            RegisterId(id);
            PlayerPrefs.Save();
        }

        /// <summary>Cancella tutti i livelli salvati: una nuova partita riparte dai valori dei prefab.</summary>
        public static void ResetAll()
        {
            string ids = PlayerPrefs.GetString(IdsKey, string.Empty);
            string[] split = ids.Split(',');
            for (int i = 0; i < split.Length; i++)
            {
                if (!string.IsNullOrEmpty(split[i])) PlayerPrefs.DeleteKey(LevelKeyPrefix + split[i]);
            }

            for (int i = 0; i < LegacyIds.Length; i++)
                PlayerPrefs.DeleteKey(LevelKeyPrefix + LegacyIds[i]);

            PlayerPrefs.DeleteKey(IdsKey);
            PlayerPrefs.Save();
        }

        private static void RegisterId(string id)
        {
            string ids = PlayerPrefs.GetString(IdsKey, string.Empty);
            string[] split = ids.Split(',');
            for (int i = 0; i < split.Length; i++)
            {
                if (split[i] == id) return;
            }

            PlayerPrefs.SetString(IdsKey, string.IsNullOrEmpty(ids) ? id : ids + "," + id);
        }
    }

    /// <summary>Una mossa: nome, potenza, bersagli, effetto e cooldown usati dal menu e dall'AttackAction.</summary>
    [Serializable]
    public sealed class MoveDefinition
    {
        public string Name = "Attacco";
        public int Power = 40;

        [Tooltip("Squadra bersagliata: Enemy = avversari, Ally = la tua squadra (per i buff).")]
        public MoveTargetTeam TargetTeam = MoveTargetTeam.Enemy;

        [Tooltip("SingleTarget = un solo bersaglio scelto. WholeTeam = tutto il team scelto. Self = solo chi usa la mossa.")]
        public MoveTargetScope TargetScope = MoveTargetScope.SingleTarget;

        public MoveEffect Effect = MoveEffect.None;

        [Tooltip("Percentuale dell'effetto: 30 = +30%, -30 = -30%. " +
                 "Per CriticalChanceBonus: 100 raddoppia la probabilita' base di critico. " +
                 "Per PartyHeal: percentuale degli HP massimi di ogni bersaglio.")]
        public int EffectPercent;

        [Range(0, 100)]
        [Tooltip("Probabilita' in percentuale che l'effetto si attivi. 100 = sempre.")]
        public int EffectChance = 100;

        [Tooltip("Durata in turni degli effetti sulle statistiche.")]
        public int EffectTurns = 3;

        [Min(0)]
        [Tooltip("Turni di attesa prima di poter riusare la mossa. 0 = nessun cooldown.")]
        public int Cooldown;

        [Tooltip("Effetto sonoro della mossa: parte quando la mossa colpisce.")]
        public AudioClip Sfx;

        public MoveDefinition()
        {
        }

        public MoveDefinition(string name, int power)
        {
            Name = name;
            Power = power < 0 ? 0 : power;
        }
    }
}
