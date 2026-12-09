using UnityEditor;
using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>
    /// Inspector di PlayerBehavior: la sezione Progresso compare solo
    /// per i personaggi della squadra del giocatore.
    /// </summary>
    [CustomEditor(typeof(PlayerBehavior))]
    public sealed class PlayerBehaviorEditor : Editor
    {
        private SerializedProperty _id;
        private SerializedProperty _displayName;
        private SerializedProperty _team;
        private SerializedProperty _maxHp;
        private SerializedProperty _attack;
        private SerializedProperty _defense;
        private SerializedProperty _speed;
        private SerializedProperty _growth;
        private SerializedProperty _level;
        private SerializedProperty _moves;

        private void OnEnable()
        {
            _id = serializedObject.FindProperty("id");
            _displayName = serializedObject.FindProperty("displayName");
            _team = serializedObject.FindProperty("team");
            _maxHp = serializedObject.FindProperty("maxHp");
            _attack = serializedObject.FindProperty("attack");
            _defense = serializedObject.FindProperty("defense");
            _speed = serializedObject.FindProperty("speed");
            _growth = serializedObject.FindProperty("growth");
            _level = serializedObject.FindProperty("level");
            _moves = serializedObject.FindProperty("moves");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField("Personaggio", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_id);
            EditorGUILayout.PropertyField(_displayName);
            EditorGUILayout.PropertyField(_team);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Statistiche base", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_maxHp);
            EditorGUILayout.PropertyField(_attack);
            EditorGUILayout.PropertyField(_defense);
            EditorGUILayout.PropertyField(_speed);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Mosse", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_moves, true);

            PlayerBehavior behavior = (PlayerBehavior)target;
            if (behavior.Team == Team.Player)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Progresso", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(_growth, true);
                EditorGUILayout.PropertyField(_level);
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
