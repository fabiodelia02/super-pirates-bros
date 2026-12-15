using UnityEditor;
using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>Mostra la probabilita' di attivazione solo per le mosse con un effetto.</summary>
    [CustomPropertyDrawer(typeof(MoveDefinition))]
    public sealed class MoveDefinitionDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            SerializedProperty effect = property.FindPropertyRelative("Effect");
            bool hasEffect = effect != null && effect.intValue != 0;

            float spacing = EditorGUIUtility.standardVerticalSpacing;
            Rect line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);

            SerializedProperty iterator = property.Copy();
            SerializedProperty end = iterator.GetEndProperty();
            bool enterChildren = true;

            while (iterator.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iterator, end))
            {
                enterChildren = false;
                if (!hasEffect && iterator.name == "EffectChance") continue;

                float height = EditorGUI.GetPropertyHeight(iterator, true);
                line.height = height;
                EditorGUI.PropertyField(line, iterator, true);
                line.y += height + spacing;
            }
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            SerializedProperty effect = property.FindPropertyRelative("Effect");
            bool hasEffect = effect != null && effect.intValue != 0;

            float height = 0f;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            bool first = true;

            SerializedProperty iterator = property.Copy();
            SerializedProperty end = iterator.GetEndProperty();
            bool enterChildren = true;

            while (iterator.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iterator, end))
            {
                enterChildren = false;
                if (!hasEffect && iterator.name == "EffectChance") continue;

                if (!first) height += spacing;
                height += EditorGUI.GetPropertyHeight(iterator, true);
                first = false;
            }

            return height;
        }
    }
}
