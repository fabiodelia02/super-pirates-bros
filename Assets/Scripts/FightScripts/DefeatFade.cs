using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rpg.Combat
{
    /// <summary>
    /// Dissolve il personaggio quando il suo Combatant muore e lo nasconde a fine dissolvenza.
    /// Il BattleRunner lo aggancia al combattente del cubo; va messo sullo stesso oggetto.
    /// </summary>
    public class DefeatFade : MonoBehaviour
    {
        [SerializeField] private float fadeSeconds = 0.8f;
        [SerializeField] private bool hideWhenDone = true;

        private static int _running;
        private static int _pending;

        /// <summary>True finche' almeno una dissolvenza e' in corso o in attesa che la barra si svuoti.</summary>
        public static bool AnyRunning { get { return _running > 0 || _pending > 0; } }

        /// <summary>Scatta quando la dissolvenza di un combattente e' finita.</summary>
        public static event Action<Combatant> Faded;

        private readonly List<Material> _materials = new List<Material>();
        private Combatant _combatant;
        private bool _fading;
        private bool _waitingForBar;

        public void Bind(Combatant combatant)
        {
            if (combatant == null || _combatant == combatant) return;

            if (_combatant != null) _combatant.Defeated -= OnDefeated;

            _combatant = combatant;
            _combatant.Defeated += OnDefeated;
        }

        private void OnDisable()
        {
            if (_combatant != null) _combatant.Defeated -= OnDefeated;

            if (_waitingForBar)
            {
                BattleHealthBars.BarDepleted -= OnBarDepleted;
                _waitingForBar = false;
                _pending--;
            }

            if (!_fading) return;

            _fading = false;
            _running--;
        }

        private void OnDefeated(Combatant combatant)
        {
            if (_fading || _waitingForBar) return;

            // Con una barra in scena la dissolvenza parte solo quando la barra e' vuota.
            if (BattleHealthBars.Tracks(combatant))
            {
                _waitingForBar = true;
                _pending++;
                BattleHealthBars.BarDepleted += OnBarDepleted;
                return;
            }

            StartCoroutine(FadeRoutine());
        }

        private void OnBarDepleted(Combatant combatant)
        {
            if (!_waitingForBar || combatant != _combatant) return;

            BattleHealthBars.BarDepleted -= OnBarDepleted;
            _waitingForBar = false;
            _pending--;
            StartCoroutine(FadeRoutine());
        }

        private IEnumerator FadeRoutine()
        {
            _fading = true;
            _running++;

            // La dissolvenza parte solo quando il personaggio e' caduto a terra.
            Knockdown knockdown = GetComponent<Knockdown>();
            while (knockdown != null && knockdown.IsBound && !knockdown.IsDown)
            {
                knockdown.StartFall();
                yield return null;
            }

            PrepareTransparency();

            if (fadeSeconds > 0f)
            {
                float elapsed = 0f;
                while (elapsed < fadeSeconds)
                {
                    elapsed += Time.deltaTime;
                    SetAlpha(Mathf.Lerp(1f, 0f, Mathf.Clamp01(elapsed / fadeSeconds)));
                    yield return null;
                }
            }

            SetAlpha(0f);

            _fading = false;
            _running--;

            if (hideWhenDone) gameObject.SetActive(false);
            if (Faded != null) Faded(_combatant);
        }

        private void PrepareTransparency()
        {
            _materials.Clear();

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] materials = renderers[i].materials;
                for (int m = 0; m < materials.Length; m++)
                {
                    if (materials[m] == null) continue;

                    MakeTransparent(materials[m]);
                    _materials.Add(materials[m]);
                }
            }
        }

        private static void MakeTransparent(Material material)
        {
            material.SetOverrideTag("RenderType", "Transparent");
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);

            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        private void SetAlpha(float alpha)
        {
            for (int i = 0; i < _materials.Count; i++)
            {
                Material material = _materials[i];
                if (material == null) continue;

                if (material.HasProperty("_BaseColor")) SetAlpha(material, "_BaseColor", alpha);
                if (material.HasProperty("_Color")) SetAlpha(material, "_Color", alpha);
            }
        }

        private static void SetAlpha(Material material, string property, float alpha)
        {
            Color color = material.GetColor(property);
            color.a = alpha;
            material.SetColor(property, color);
        }
    }
}
