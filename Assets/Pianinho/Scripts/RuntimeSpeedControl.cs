using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace Pianinho
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Pianinho/Runtime Speed Control")]
    public class RuntimeSpeedControl : MonoBehaviour
    {
        [Header("Alvos (deixe vazio para achar sozinho)")]
        [SerializeField] DynamicMoveProvider m_MoveProvider;

        [Header("Velocidade fixa: + e - (ou PageUp / PageDown)")]
        [SerializeField, Min(0.05f)] float m_Step = 0.5f;
        [SerializeField, Min(0.1f)] float m_MinMultiplier = 0.25f;
        [SerializeField, Min(1f)] float m_MaxMultiplier = 10f;

        [Header("Turbo: segure a tecla para andar mais rápido")]
        [SerializeField] Key m_BoostKey = Key.LeftAlt;
        [SerializeField, Min(1f)] float m_BoostFactor = 3f;

        [SerializeField] bool m_ShowOnScreen = true;

        float m_Multiplier = 1f;
        bool m_Boosting;
        float m_BaseMoveSpeed = -1f;

        Component m_Simulator;
        string m_SimulatorStatus = "procurando";
        readonly Dictionary<PropertyInfo, float> m_SimulatorBase = new Dictionary<PropertyInfo, float>();

        float effectiveMultiplier => m_Multiplier * (m_Boosting ? m_BoostFactor : 1f);

        void Start()
        {
            if (m_MoveProvider == null)
                m_MoveProvider = FindFirstObjectByType<DynamicMoveProvider>();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            bool up = keyboard.equalsKey.wasPressedThisFrame
                      || keyboard.numpadPlusKey.wasPressedThisFrame
                      || keyboard.pageUpKey.wasPressedThisFrame;
            bool down = keyboard.minusKey.wasPressedThisFrame
                        || keyboard.numpadMinusKey.wasPressedThisFrame
                        || keyboard.pageDownKey.wasPressedThisFrame;

            bool changed = false;
            if (up)
            {
                m_Multiplier = Mathf.Clamp(m_Multiplier + m_Step, m_MinMultiplier, m_MaxMultiplier);
                changed = true;
            }
            else if (down)
            {
                m_Multiplier = Mathf.Clamp(m_Multiplier - m_Step, m_MinMultiplier, m_MaxMultiplier);
                changed = true;
            }

            bool boosting = keyboard[m_BoostKey].isPressed;
            if (boosting != m_Boosting)
            {
                m_Boosting = boosting;
                changed = true;
            }

            if (changed)
                ApplyAll();
        }

        void ApplyAll()
        {
            ApplyToMoveProvider();
            ApplyToSimulator();
            Debug.Log($"[Velocidade] x{effectiveMultiplier:0.##} | MoveProvider: {(m_MoveProvider != null ? "achado" : "NAO achado")} | Simulador: {m_SimulatorStatus}");
        }

        void ApplyToMoveProvider()
        {
            if (m_MoveProvider == null)
                return;

            if (m_BaseMoveSpeed < 0f)
                m_BaseMoveSpeed = m_MoveProvider.velocidadeMovimentoPlayer;

            m_MoveProvider.velocidadeMovimentoPlayer = m_BaseMoveSpeed * effectiveMultiplier;
        }

        void ApplyToSimulator()
        {
            if (m_Simulator == null)
                m_Simulator = FindSimulator();
            if (m_Simulator == null)
            {
                m_SimulatorStatus = "NAO achado";
                return;
            }

            if (m_SimulatorBase.Count == 0)
                CollectSimulatorSpeeds();

            foreach (var pair in m_SimulatorBase)
                pair.Key.SetValue(m_Simulator, pair.Value * effectiveMultiplier);

            m_SimulatorStatus = $"{m_Simulator.GetType().Name} ({m_SimulatorBase.Count} velocidades)";
        }

        Component FindSimulator()
        {
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour == null)
                    continue;
                var typeName = behaviour.GetType().Name;
                if (typeName == "XRDeviceSimulator" || typeName == "XRInteractionSimulator")
                    return behaviour;
            }
            return null;
        }

        void CollectSimulatorSpeeds()
        {
            var flags = BindingFlags.Public | BindingFlags.Instance;
            foreach (var property in m_Simulator.GetType().GetProperties(flags))
            {
                if (property.PropertyType != typeof(float) || !property.CanRead || !property.CanWrite)
                    continue;

                string name = property.Name.ToLowerInvariant();
                if (!name.Contains("translate") || !name.Contains("speed"))
                    continue;

                m_SimulatorBase[property] = (float)property.GetValue(m_Simulator);
                Debug.Log($"[Velocidade] simulador: {property.Name} = {m_SimulatorBase[property]}");
            }
        }

        void OnGUI()
        {
            if (!m_ShowOnScreen)
                return;

            var style = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
            style.normal.textColor = Color.yellow;
            GUI.Label(new Rect(10f, Screen.height - 34f, 520f, 28f),
                $"Velocidade x{effectiveMultiplier:0.##}   (+ / -   |   segure {m_BoostKey} = turbo)", style);
        }
    }
}