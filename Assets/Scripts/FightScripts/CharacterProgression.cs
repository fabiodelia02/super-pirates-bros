using System;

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
        PartyHeal
    }

    /// <summary>Una mossa: nome, potenza e effetto usati dal menu e dall'AttackAction.</summary>
    [Serializable]
    public sealed class MoveDefinition
    {
        public string Name = "Attacco";
        public int Power = 40;
        public MoveEffect Effect = MoveEffect.None;

        /// <summary>Variazione percentuale: 0.3 = +30%, -0.3 = -30%. Per PartyHeal e' la frazione di HP curata.</summary>
        public float EffectAmount;

        /// <summary>Durata in turni degli effetti sulle statistiche.</summary>
        public int EffectTurns = 3;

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
