using System;
using TMPro;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class UITextJokerWave2D : MonoBehaviour
    {
        [SerializeField] private TMP_Text targetText;
        [SerializeField, Min(0f)] private float amplitude = 7f;
        [SerializeField, Min(0f)] private float secondaryAmplitude = 2.5f;
        [SerializeField, Min(0.1f)] private float waveSpeed = 4.5f;
        [SerializeField, Min(0.1f)] private float secondarySpeed = 11.5f;
        [SerializeField, Min(0f)] private float phaseStep = 0.65f;
        [SerializeField, Min(0f)] private float noiseSpeed = 1.8f;
        [SerializeField, Min(0f)] private float noiseAmplitude = 1.5f;
        [SerializeField, Min(0f)] private float horizontalDrift = 0.75f;
        [SerializeField, Min(0f)] private float characterPhaseJitter = 1.2f;
        [SerializeField] private bool useUnscaledTime = true;
        [SerializeField] private bool animateInEditMode = false;

        private TMP_MeshInfo[] cachedMeshInfo;
        private string cachedText;
        private int cachedCharacterCount = -1;
        private bool needsRefresh = true;

        private void Reset()
        {
            AutoBind();
            MarkDirty();
        }

        private void Awake()
        {
            AutoBind();
            MarkDirty();
        }

        private void OnEnable()
        {
            AutoBind();
            MarkDirty();
        }

        private void OnDisable()
        {
            cachedMeshInfo = null;
            cachedText = null;
            cachedCharacterCount = -1;
        }

        private void OnValidate()
        {
            AutoBind();
            MarkDirty();
        }

        private void LateUpdate()
        {
            if (targetText == null)
            {
                return;
            }

            if (!Application.isPlaying && !animateInEditMode)
            {
                return;
            }

            if (needsRefresh || HasTextChanged())
            {
                RefreshCache();
            }

            if (cachedMeshInfo == null || cachedCharacterCount <= 0)
            {
                return;
            }

            Animate();
        }

        public void MarkDirty()
        {
            needsRefresh = true;
        }

        private void AutoBind()
        {
            if (targetText == null)
            {
                targetText = GetComponent<TMP_Text>();
            }
        }

        private bool HasTextChanged()
        {
            if (targetText == null)
            {
                return false;
            }

            int currentCharacterCount = targetText.textInfo != null ? targetText.textInfo.characterCount : -1;
            if (!string.Equals(cachedText, targetText.text, StringComparison.Ordinal))
            {
                return true;
            }

            return currentCharacterCount != cachedCharacterCount || targetText.havePropertiesChanged;
        }

        private void RefreshCache()
        {
            if (targetText == null)
            {
                return;
            }

            targetText.ForceMeshUpdate();
            cachedMeshInfo = targetText.textInfo.CopyMeshInfoVertexData();
            cachedText = targetText.text;
            cachedCharacterCount = targetText.textInfo.characterCount;
            needsRefresh = false;
        }

        private void Animate()
        {
            if (targetText == null || cachedMeshInfo == null)
            {
                return;
            }

            TMP_TextInfo textInfo = targetText.textInfo;
            if (textInfo == null || textInfo.meshInfo == null)
            {
                return;
            }

            float time = useUnscaledTime ? Time.unscaledTime : Time.time;
            for (int materialIndex = 0; materialIndex < textInfo.meshInfo.Length; materialIndex++)
            {
                if (materialIndex >= cachedMeshInfo.Length)
                {
                    break;
                }

                Vector3[] destinationVertices = textInfo.meshInfo[materialIndex].vertices;
                Vector3[] sourceVertices = cachedMeshInfo[materialIndex].vertices;
                if (destinationVertices == null || sourceVertices == null)
                {
                    continue;
                }

                Array.Copy(sourceVertices, destinationVertices, Math.Min(sourceVertices.Length, destinationVertices.Length));
            }

            for (int characterIndex = 0; characterIndex < textInfo.characterCount; characterIndex++)
            {
                TMP_CharacterInfo characterInfo = textInfo.characterInfo[characterIndex];
                if (!characterInfo.isVisible)
                {
                    continue;
                }

                int materialIndex = characterInfo.materialReferenceIndex;
                if (materialIndex < 0 || materialIndex >= textInfo.meshInfo.Length || materialIndex >= cachedMeshInfo.Length)
                {
                    continue;
                }

                int vertexIndex = characterInfo.vertexIndex;
                Vector3[] vertices = textInfo.meshInfo[materialIndex].vertices;
                if (vertices == null || vertexIndex + 3 >= vertices.Length)
                {
                    continue;
                }

                float seed = ComputeSeed(characterIndex, cachedText);
                float phase = time * waveSpeed + characterIndex * phaseStep + seed * characterPhaseJitter;
                float secondaryPhase = time * secondarySpeed + seed * 13.37f + characterIndex * 0.17f;
                float noise = Mathf.PerlinNoise(seed * 9.17f, time * noiseSpeed) - 0.5f;
                float wave = Mathf.Sin(phase) * amplitude;
                float secondary = Mathf.Sin(secondaryPhase) * secondaryAmplitude;
                float irregular = noise * noiseAmplitude;
                float totalY = wave + secondary + irregular;
                float totalX = Mathf.Sin(phase * 0.75f + seed * 4.9f) * horizontalDrift * 0.35f;

                Vector3 offset = new(totalX, totalY, 0f);
                vertices[vertexIndex + 0] += offset;
                vertices[vertexIndex + 1] += offset;
                vertices[vertexIndex + 2] += offset;
                vertices[vertexIndex + 3] += offset;
            }

            for (int i = 0; i < textInfo.meshInfo.Length; i++)
            {
                targetText.UpdateGeometry(textInfo.meshInfo[i].mesh, i);
            }
        }

        private static float ComputeSeed(int characterIndex, string text)
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + characterIndex;
                hash = hash * 31 + (text != null ? text.GetHashCode() : 0);
                hash ^= hash << 13;
                hash ^= hash >> 17;
                hash ^= hash << 5;
                return (hash & int.MaxValue) / (float)int.MaxValue;
            }
        }
    }
}
