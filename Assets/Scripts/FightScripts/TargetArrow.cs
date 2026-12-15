using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Combat
{
    /// <summary>Freccia sopra il personaggio bersagliato: segue la testa e oscilla piano.</summary>
    public sealed class TargetArrow : MonoBehaviour
    {
        [SerializeField] private float screenOffset = 16f;
        [SerializeField] private float bobHeight = 6f;
        [SerializeField] private float bobSpeed = 4f;
        [SerializeField] private float arrowSize = 34f;
        [SerializeField] private Color arrowColor = Color.white;
        [Tooltip("Secondi tra un calcolo e l'altro del punto piu' alto del modello.")]
        [SerializeField] private float topRefreshSeconds = 0.2f;

        private GameObject _canvasObject;
        private RectTransform _arrow;
        private GameObject _body;
        private Renderer[] _renderers;
        private Transform _head;
        private Camera _camera;
        private Sprite _sprite;
        private Texture2D _texture;
        private float _topY;
        private float _nextTopTime;

        public void Show(GameObject body)
        {
            if (_arrow == null) Build();
            if (_arrow == null) return;

            _body = body;
            _renderers = body != null ? body.GetComponentsInChildren<Renderer>() : null;
            _head = body != null ? FindHead(body) : null;
            _nextTopTime = 0f;
            RefreshTop();

            _arrow.gameObject.SetActive(body != null);
        }

        public void Hide()
        {
            _body = null;
            _renderers = null;
            _head = null;
            if (_arrow != null) _arrow.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_body == null || _arrow == null) return;

            if (!_body.activeInHierarchy)
            {
                _arrow.gameObject.SetActive(false);
                return;
            }

            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            if (Time.time >= _nextTopTime)
            {
                _nextTopTime = Time.time + Mathf.Max(0.05f, topRefreshSeconds);
                RefreshTop();
            }

            Vector3 screen = _camera.WorldToScreenPoint(HeadPosition());
            if (screen.z < 0f)
            {
                _arrow.gameObject.SetActive(false);
                return;
            }

            _arrow.gameObject.SetActive(true);
            float bob = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            _arrow.anchoredPosition = new Vector2(screen.x, screen.y + screenOffset + bob);
        }

        private Vector3 HeadPosition()
        {
            // Orizzontale sulla testa, verticale sul punto piu' alto del modello.
            // La distanza in pixel la aggiunge LateUpdate, cosi' resta uguale su ogni personaggio.
            Vector3 center = _head != null ? _head.position : _body.transform.position;
            return new Vector3(center.x, _topY, center.z);
        }

        /// <summary>Punto piu' alto del modello, preso dai suoi limiti.</summary>
        private void RefreshTop()
        {
            if (_renderers == null) return;

            float top = float.MinValue;

            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer renderer = _renderers[i];
                if (renderer == null || !renderer.enabled) continue;

                SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
                float rendererTop = skinned != null ? SkinnedTop(skinned) : renderer.bounds.max.y;
                if (rendererTop > top) top = rendererTop;
            }

            if (top > float.MinValue) _topY = top;
        }

        /// <summary>
        /// Limiti del modello skinnato: localBounds e' nello spazio del root bone,
        /// mentre bounds li trasforma con il transform del renderer. Con rig diversi bounds sbaglia,
        /// quindi qui li trasformo con il root bone.
        /// </summary>
        private static float SkinnedTop(SkinnedMeshRenderer skinned)
        {
            Bounds local = skinned.localBounds;
            Transform reference = skinned.rootBone != null ? skinned.rootBone : skinned.transform;

            Vector3 center = reference.TransformPoint(local.center);
            Vector3 scale = reference.lossyScale;
            return center.y + Mathf.Abs(local.extents.y * scale.y);
        }

        private static Transform FindHead(GameObject body)
        {
            SkinnedMeshRenderer[] skinned = body.GetComponentsInChildren<SkinnedMeshRenderer>();

            for (int i = 0; i < skinned.Length; i++)
            {
                Transform[] bones = skinned[i].bones;
                if (bones == null) continue;

                for (int b = 0; b < bones.Length; b++)
                {
                    if (bones[b] == null) continue;
                    if (bones[b].name.ToLowerInvariant().Contains("head")) return bones[b];
                }
            }

            return null;
        }

        private void Build()
        {
            _canvasObject = new GameObject("TargetArrowCanvas", typeof(Canvas));
            _canvasObject.layer = 5;

            Canvas canvas = _canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2;

            GameObject arrowObject = new GameObject("Arrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            arrowObject.layer = 5;

            _arrow = (RectTransform)arrowObject.transform;
            _arrow.SetParent(_canvasObject.transform, false);
            _arrow.anchorMin = Vector2.zero;
            _arrow.anchorMax = Vector2.zero;
            _arrow.pivot = new Vector2(0.5f, 0.5f);
            _arrow.sizeDelta = new Vector2(arrowSize, arrowSize);

            Image image = arrowObject.GetComponent<Image>();
            image.sprite = TriangleSprite();
            image.color = arrowColor;
            image.raycastTarget = false;

            _arrow.gameObject.SetActive(false);
        }

        /// <summary>Triangolo bianco che punta in basso, disegnato a runtime: nessuna immagine da importare.</summary>
        private Sprite TriangleSprite()
        {
            if (_sprite != null) return _sprite;

            const int size = 32;
            _texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _texture.filterMode = FilterMode.Bilinear;
            _texture.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float halfWidth = half * (y / (float)(size - 1));

                for (int x = 0; x < size; x++)
                {
                    float distance = Mathf.Abs(x + 0.5f - half);
                    pixels[y * size + x] = distance <= halfWidth ? Color.white : Color.clear;
                }
            }

            _texture.SetPixels(pixels);
            _texture.Apply();

            _sprite = Sprite.Create(_texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            return _sprite;
        }

        private void OnDestroy()
        {
            if (_canvasObject != null) Destroy(_canvasObject);
            if (_sprite != null) Destroy(_sprite);
            if (_texture != null) Destroy(_texture);
        }
    }
}
