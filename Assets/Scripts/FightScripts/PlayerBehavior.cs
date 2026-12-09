using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>
    /// Dati di un combattente in scena: uno per cubo/personaggio.
    /// Non contiene logica di turni: il BattleRunner legge questi campi
    /// e costruisce i Combatant del motore.
    /// </summary>
    public class PlayerBehavior : MonoBehaviour
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private Team team;

        [SerializeField] private int maxHp;
        [SerializeField] private int attack;
        [SerializeField] private int defense;
        [SerializeField] private int speed;

        [Tooltip("Incrementi applicati a ogni livello. Usato solo dalla squadra del giocatore.")]
        [SerializeField] private StatGrowth growth = new StatGrowth(1, 3, 1, 1);
        [SerializeField] private int level = 1;

        [Tooltip("Mosse disponibili in battaglia. Vuoto: usa un attacco base.")]
        [SerializeField] private List<MoveDefinition> moves = new List<MoveDefinition>();

        public string Id { get { return id; } }
        public string DisplayName { get { return displayName; } }
        public Team Team { get { return team; } }
        public int MaxHp { get { return maxHp; } }
        public int Attack { get { return attack; } }
        public int Defense { get { return defense; } }
        public int Speed { get { return speed; } }
        public StatGrowth Growth { get { return growth; } }
        public int Level { get { return level; } }
        public IReadOnlyList<MoveDefinition> Moves { get { return moves; } }

        private void OnValidate()
        {
            maxHp = Mathf.Max(1, maxHp);
            attack = Mathf.Max(0, attack);
            defense = Mathf.Max(0, defense);
            speed = Mathf.Max(1, speed);
            level = Mathf.Max(1, level);
            if (string.IsNullOrEmpty(id)) id = name;
            if (string.IsNullOrEmpty(displayName)) displayName = name;
        }
    }
}
