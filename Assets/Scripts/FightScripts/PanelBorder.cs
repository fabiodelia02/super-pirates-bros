using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Combat
{
    /// <summary>Bordo bianco sottile intorno a un pannello.</summary>
    public sealed class PanelBorder : MonoBehaviour
    {
        [SerializeField] private Color color = Color.white;
        [SerializeField] private float thickness = 2f;

        private void Awake()
        {
            AddEdge("Top", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -thickness), Vector2.zero);
            AddEdge("Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(0f, thickness));
            AddEdge("Left", Vector2.zero, new Vector2(0f, 1f),
                Vector2.zero, new Vector2(thickness, 0f));
            AddEdge("Right", new Vector2(1f, 0f), Vector2.one,
                new Vector2(-thickness, 0f), Vector2.zero);
        }

        private void AddEdge(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = gameObject.layer;

            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;

            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }
    }
}
