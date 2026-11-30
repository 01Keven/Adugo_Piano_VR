using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Pianinho
{
    /// <summary>
    /// Teclas soltas, com cara de tecla de piano, dispostas em arco ao redor do jogador.
    /// <list type="bullet">
    /// <item>Este objeto é o centro do arco: fica logo abaixo da cabeça e olha para +Z (para a frente).</item>
    /// <item>O raio em cada direção vem do alcance medido (<see cref="SessionConfig.RadiusAt"/>), a abertura é
    /// <see cref="SessionConfig.arcAngle"/> e o número de teclas é <see cref="SessionConfig.keyCount"/>.</item>
    /// <item>Cada tecla é virada para o centro e inclinada <see cref="SessionConfig.keyTilt"/> graus, com a
    /// borda de trás mais alta, para o jogador ver a face dela de frente.</item>
    /// </list>
    /// Num arco fechado com muitas teclas, a largura delas diminui para não se encostarem.
    /// </summary>
    public class PianoKeyboard : MonoBehaviour
    {
        [Header("Dimensões (metros)")]
        [Tooltip("Largura máxima de cada tecla. Diminui sozinha se o arco ficar apertado.")]
        [SerializeField] float m_KeyWidth = 0.085f;
        [SerializeField] float m_MinKeyWidth = 0.035f;
        [Tooltip("Espaço mínimo entre duas teclas vizinhas.")]
        [SerializeField] float m_MinKeyGap = 0.025f;
        [SerializeField] float m_KeyLength = 0.20f;
        [SerializeField] float m_KeyHeight = 0.025f;

        [Header("Aparência")]
        [SerializeField] KeyPalette m_Palette;
        [SerializeField] Material m_KeyMaterial;

        [Header("Som")]
        [SerializeField] bool m_ClickOnPress = true;
        [SerializeField, Range(0f, 1f)] float m_ClickVolume = 0.35f;

        readonly List<PianoKey> m_Keys = new List<PianoKey>();
        Transform m_KeysRoot;
        AudioSource m_Audio;
        AudioClip m_Click;
        Material m_RuntimeMaterial;
        int m_BuiltCount = -1;
        float m_BuiltDepth = -1f;
        (float, float, float, float, float, float) m_LaidKey;

        /// <summary>O que define a posição das teclas; se mudar, as teclas são reposicionadas.</summary>
        static (float, float, float, float, float, float) LayoutKey(SessionConfig c) =>
            (c.reachForward, c.reachLeft, c.reachRight, c.reachUse, c.arcAngle, c.keyTilt);

        public IReadOnlyList<PianoKey> keys => m_Keys;
        public KeyPalette palette => m_Palette != null ? m_Palette : KeyPalette.Default;

        /// <summary>Largura atual de cada tecla, em metros.</summary>
        public float keyWidth { get; private set; }

        public float keyLength => m_KeyLength;

        /// <summary>Uma tecla foi tocada até o fim. Informa qual tecla e com qual mão.</summary>
        public event Action<PianoKey, InteractorHandedness> KeyPressed;
        public event Action<PianoKey> KeyReleased;

        /// <summary>As teclas foram recriadas ou mudaram de lugar (número, raio, abertura ou inclinação).</summary>
        public event Action Rebuilt;

        void OnEnable()
        {
            Session.Changed += OnSessionChanged;
            Build();
        }

        void OnDisable() => Session.Changed -= OnSessionChanged;

        void OnDestroy()
        {
            if (m_RuntimeMaterial != null)
                Destroy(m_RuntimeMaterial);
            if (m_Click != null)
                Destroy(m_Click);
        }

        void OnSessionChanged(SessionConfig config)
        {
            if (config.keyCount != m_BuiltCount || !Mathf.Approximately(config.pressDepth, m_BuiltDepth))
                Build();
            else if (LayoutKey(config) != m_LaidKey)
                Layout();
        }

        /// <summary>Recria as teclas a partir da sessão atual.</summary>
        public void Build()
        {
            var config = Session.Current;
            var count = Mathf.Clamp(config.keyCount, SessionConfig.MinKeys, SessionConfig.MaxKeys);

            if (m_KeysRoot == null)
            {
                m_KeysRoot = new GameObject("Keys").transform;
                m_KeysRoot.SetParent(transform, false);
            }
            foreach (var key in m_Keys)
            {
                key.Pressed -= OnKeyPressed;
                key.Released -= OnKeyReleased;
                Destroy(key.gameObject);
            }
            m_Keys.Clear();

            for (var i = 0; i < count; i++)
            {
                var go = new GameObject();
                go.transform.SetParent(m_KeysRoot, false);
                var key = go.AddComponent<PianoKey>();
                key.Pressed += OnKeyPressed;
                key.Released += OnKeyReleased;
                m_Keys.Add(key);
            }

            m_BuiltCount = count;
            m_BuiltDepth = config.pressDepth;
            Layout();
        }

        /// <summary>Reposiciona as teclas no arco sem recriá-las.</summary>
        public void Layout()
        {
            var config = Session.Current;
            var count = m_Keys.Count;
            if (count == 0)
                return;

            var arc = config.arcAngle;
            var step = count > 1 ? arc / (count - 1) : 0f;

            // Distância entre os centros de duas teclas vizinhas (corda do arco), no ponto mais apertado.
            var spacing = count > 1 ? 2f * config.MinRadiusInArc * Mathf.Sin(step * 0.5f * Mathf.Deg2Rad) : m_KeyWidth + m_MinKeyGap;
            keyWidth = Mathf.Clamp(spacing - m_MinKeyGap, m_MinKeyWidth, m_KeyWidth);

            var size = new Vector3(keyWidth, m_KeyHeight, m_KeyLength);
            var material = GetMaterial();
            for (var i = 0; i < count; i++)
            {
                var angle = count > 1 ? -arc * 0.5f + step * i : 0f;
                // Virada para o centro (yaw) e inclinada com a borda de trás para cima (pitch negativo).
                var rotation = Quaternion.Euler(0f, angle, 0f) * Quaternion.Euler(-config.keyTilt, 0f, 0f);
                // Cada direção usa o próprio alcance: o arco pode ficar levemente assimétrico.
                var surfaceCenter = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, config.RadiusAt(angle));
                // O objeto da tecla fica pressDepth abaixo da superfície, ao longo da normal da tecla.
                var keyRoot = surfaceCenter - rotation * Vector3.up * config.pressDepth;

                var key = m_Keys[i];
                key.transform.SetLocalPositionAndRotation(keyRoot, rotation);
                key.Setup(i, size, config.pressDepth, palette, material);
            }

            m_LaidKey = LayoutKey(config);
            Rebuilt?.Invoke();
        }

        /// <summary>Muda a cor de todas as teclas para um estado.</summary>
        public void SetAll(KeyState state)
        {
            foreach (var key in m_Keys)
                key.SetState(state);
        }

        Material GetMaterial()
        {
            if (m_KeyMaterial != null)
                return m_KeyMaterial;
            if (m_RuntimeMaterial == null)
            {
                var source = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.defaultMaterial : null;
                if (source == null)
                {
                    Debug.LogError("Pianinho: nenhum material padrão do URP encontrado. Atribua um Key Material no teclado.", this);
                    return null;
                }
                m_RuntimeMaterial = new Material(source) { name = "Pianinho Key (runtime)" };
                if (m_RuntimeMaterial.HasProperty("_Smoothness"))
                    m_RuntimeMaterial.SetFloat("_Smoothness", 0.35f);
            }
            return m_RuntimeMaterial;
        }

        void OnKeyPressed(PianoKey key, InteractorHandedness hand)
        {
            if (m_ClickOnPress)
                PlayClick(key.transform.position);
            KeyPressed?.Invoke(key, hand);
        }

        void OnKeyReleased(PianoKey key) => KeyReleased?.Invoke(key);

        void PlayClick(Vector3 position)
        {
            if (m_Audio == null)
            {
                var go = new GameObject("Click Audio");
                go.transform.SetParent(transform, false);
                m_Audio = go.AddComponent<AudioSource>();
                m_Audio.playOnAwake = false;
                m_Audio.spatialBlend = 0.6f;
            }
            m_Click ??= CreateClick();
            // O clique sai da posição da tecla tocada.
            m_Audio.transform.position = position;
            m_Audio.PlayOneShot(m_Click, m_ClickVolume);
        }

        /// <summary>Clique curto e suave gerado em código, para não depender de arquivo de áudio.</summary>
        static AudioClip CreateClick()
        {
            const int sampleRate = 44100;
            const float duration = 0.06f;
            var samples = new float[(int)(sampleRate * duration)];
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)sampleRate;
                var envelope = Mathf.Exp(-t * 70f);
                samples[i] = envelope * (0.7f * Mathf.Sin(2f * Mathf.PI * 660f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 1320f * t));
            }
            var clip = AudioClip.Create("Pianinho Click", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
