using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Pianinho
{
    /// <summary>
    /// Mede o alcance do participante: por alguns segundos ele estica os braços o máximo que consegue com
    /// conforto, para a frente e para cada lado, e o maior alcance em cada direção vai para a sessão.
    /// A distância é horizontal, a partir da cabeça (o mesmo ponto de onde sai o raio do arco).
    /// </summary>
    public class ReachMeasurement : MonoBehaviour
    {
        /// <summary>Resultado de uma medição. Zero numa direção = não foi alcançada nessa medição.</summary>
        public struct Result
        {
            public float forward, left, right;
            public bool any => forward > 0f || left > 0f || right > 0f;
        }

        [Tooltip("Duração da medição, em segundos.")]
        [SerializeField] float m_Duration = 5f;

        [Tooltip("Direções: frente = até este ângulo para cada lado; além disso conta como esquerda ou direita.")]
        [SerializeField] float m_ForwardHalfAngle = 30f;

        [Tooltip("Centro do arco, usado como referência de \"frente\". Vazio = direção da cabeça.")]
        [SerializeField] Transform m_Reference;

        [Tooltip("Cabeça do jogador. Vazio = Camera.main.")]
        [SerializeField] Transform m_Head;

        Coroutine m_Running;

        public bool isMeasuring => m_Running != null;
        public float duration => m_Duration;

        /// <summary>A cada quadro durante a medição: segundos restantes e o melhor até agora.</summary>
        public event Action<float, Result> Progress;
        /// <summary>Fim da medição, já aplicada à sessão.</summary>
        public event Action<Result> Finished;

        Transform Head
        {
            get
            {
                if (m_Head == null && Camera.main != null)
                    m_Head = Camera.main.transform;
                return m_Head;
            }
        }

        void Awake()
        {
            if (m_Reference == null)
            {
                var keyboard = FindAnyObjectByType<PianoKeyboard>();
                if (keyboard != null)
                    m_Reference = keyboard.transform;
            }
        }

        /// <summary>
        /// Cancela uma medição em andamento e volta o alcance para o padrão (como se nunca tivesse medido).
        /// </summary>
        public void ResetToDefault()
        {
            if (m_Running != null)
            {
                StopCoroutine(m_Running);
                m_Running = null;
            }
            var config = Session.Current;
            config.reachForward = config.reachLeft = config.reachRight = SessionConfig.DefaultReach;
            config.reachMeasured = false;
            Session.NotifyChanged();
        }

        public void StartMeasuring()
        {
            if (m_Running != null)
                StopCoroutine(m_Running);
            m_Running = StartCoroutine(Measure());
        }

        IEnumerator Measure()
        {
            var best = new Result();
            var end = Time.realtimeSinceStartup + m_Duration;
            while (Time.realtimeSinceStartup < end)
            {
                Sample(ref best);
                Progress?.Invoke(Mathf.Max(0f, end - Time.realtimeSinceStartup), best);
                yield return null;
            }

            Apply(best);
            m_Running = null;
            Finished?.Invoke(best);
        }

        void Sample(ref Result best)
        {
            var head = Head;
            if (head == null)
                return;

            var forward = m_Reference != null ? m_Reference.forward : head.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude < 1e-4f ? Vector3.forward : forward.normalized;

            foreach (var poke in FindObjectsByType<XRPokeInteractor>())
            {
                if (!poke.isActiveAndEnabled || poke.handedness == InteractorHandedness.None)
                    continue;
                var tip = poke.attachTransform != null ? poke.attachTransform.position : poke.transform.position;
                var flat = tip - head.position;
                flat.y = 0f;
                var distance = flat.magnitude;
                if (distance < 0.05f)
                    continue;

                var angle = Vector3.SignedAngle(forward, flat, Vector3.up);
                if (Mathf.Abs(angle) <= m_ForwardHalfAngle)
                    best.forward = Mathf.Max(best.forward, distance);
                else if (angle < 0f && angle >= -135f)
                    best.left = Mathf.Max(best.left, distance);
                else if (angle > 0f && angle <= 135f)
                    best.right = Mathf.Max(best.right, distance);
            }
        }

        /// <summary>
        /// Leva para a sessão as direções que foram medidas. Uma direção que não foi alcançada mantém o
        /// valor anterior.
        /// </summary>
        static void Apply(Result result)
        {
            if (!result.any)
                return;
            var config = Session.Current;
            if (result.forward > 0f)
                config.reachForward = result.forward;
            if (result.left > 0f)
                config.reachLeft = result.left;
            if (result.right > 0f)
                config.reachRight = result.right;
            config.reachMeasured = true;
            Session.NotifyChanged();
        }
    }
}
