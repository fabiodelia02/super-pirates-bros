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
        [Header("Identita'")]
        [SerializeField] private string id = "p0";
        [SerializeField] private string displayName = "Eroe 1";
        [SerializeField] private Team team = Team.Player;

        [Header("Statistiche base")]
        [SerializeField] private int maxHp = 120;
        [SerializeField] private int attack = 18;
        [SerializeField] private int defense = 6;
        [SerializeField] private int speed = 12;

        public string Id { get { return id; } }
        public string DisplayName { get { return displayName; } }
        public Team Team { get { return team; } }
        public int MaxHp { get { return maxHp; } }
        public int Attack { get { return attack; } }
        public int Defense { get { return defense; } }
        public int Speed { get { return speed; } }

        private void OnValidate()
        {
            maxHp = Mathf.Max(1, maxHp);
            attack = Mathf.Max(0, attack);
            defense = Mathf.Max(0, defense);
            speed = Mathf.Max(1, speed);
            if (string.IsNullOrEmpty(id)) id = name;
            if (string.IsNullOrEmpty(displayName)) displayName = name;
        }
    }
}
