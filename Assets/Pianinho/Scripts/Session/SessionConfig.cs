using System;
using UnityEngine;

namespace Pianinho
{
    /// <summary>Modo de jogo definido no GDD.</summary>
    public enum GameMode
    {
        /// <summary>Tecla atual em azul e a próxima em roxo.</summary>
        Guided,
        /// <summary>Só a tecla atual acende; mede o tempo de reação.</summary>
        Reflex,
    }

    /// <summary>Qual lado do corpo está sendo exercitado.</summary>
    public enum BodySide
    {
        Both,
        Left,
        Right,
    }

    /// <summary>O que acontece quando o trecho termina e o paciente ainda não tocou a próxima tecla.</summary>
    public enum WaitRule
    {
        /// <summary>A música pausa e espera, sem pressão de tempo.</summary>
        PauseAndWait,
        /// <summary>A música também espera, mas tocar perto do fim do trecho vale mais pontos.</summary>
        ScoreRhythm,
    }

    /// <summary>
    /// Tudo o que o fisioterapeuta pode ajustar numa sessão fica aqui, com valores padrão.
    /// Novas opções entram como campos desta classe, e o resto do jogo lê daqui.
    /// </summary>
    [Serializable]
    public class SessionConfig
    {
        public const int MinKeys = 5;
        public const int MaxKeys = 12;
        public const float MinArcAngle = 60f;
        public const float MaxArcAngle = 180f;
        public const float MaxKeyTilt = 70f;
        public static readonly int[] AllowedBeatsPerSegment = { 1, 2, 4 };

        [Header("Paciente")]
        public string patientName = "";

        [Header("Partida")]
        public GameMode mode = GameMode.Guided;
        public BodySide side = BodySide.Both;
        public WaitRule waitRule = WaitRule.PauseAndWait;

        [Tooltip("Batidas da música tocadas a cada tecla certa (1, 2 ou 4).")]
        public int beatsPerSegment = 4;

        [Tooltip("Velocidade da música em relação ao original (1 = normal).")]
        [Range(0.5f, 1.5f)] public float tempo = 1f;

        [Header("Teclado")]
        [Range(MinKeys, MaxKeys)] public int keyCount = 8;

        [Tooltip("Quanto a tecla precisa afundar, em metros, para contar como toque.")]
        [Range(0.005f, 0.04f)] public float pressDepth = 0.015f;

        [Tooltip("Abertura do arco de teclas, em graus (da primeira à última tecla).")]
        [Range(MinArcAngle, MaxArcAngle)] public float arcAngle = 120f;

        [Tooltip("Inclinação das teclas para o jogador, em graus (0 = deitada; a borda de trás sobe).")]
        [Range(0f, MaxKeyTilt)] public float keyTilt = 35f;

        [Header("Alcance (distância horizontal a partir da cabeça, em metros)")]
        [Tooltip("Maior alcance confortável para a frente.")]
        [Range(MinReach, MaxReach)] public float reachForward = DefaultReach;
        [Tooltip("Maior alcance confortável para a esquerda.")]
        [Range(MinReach, MaxReach)] public float reachLeft = DefaultReach;
        [Tooltip("Maior alcance confortável para a direita.")]
        [Range(MinReach, MaxReach)] public float reachRight = DefaultReach;
        [Tooltip("Verdadeiro depois que o alcance foi medido; falso = valores padrão.")]
        public bool reachMeasured;

        [Tooltip("Quanto do alcance medido o arco usa (0,5 a 1). As teclas nunca passam de 100%.")]
        [Range(MinReachUse, 1f)] public float reachUse = 0.75f;

        [Header("Altura (em relação à cabeça)")]
        [Tooltip("Quanto as teclas ficam abaixo da cabeça, em metros.")]
        [Range(0.1f, 0.9f)] public float keyboardBelowHead = 0.45f;

        [Tooltip("Limite de segurança: as teclas nunca ficam mais baixas que isso abaixo da cabeça, em metros.")]
        [Range(0.2f, 0.9f)] public float maxBelowHead = 0.65f;

        public const float MinReach = 0.25f;
        public const float MaxReach = 1f;
        /// <summary>Alcance usado enquanto ninguém mediu: conservador para um adulto sentado.</summary>
        public const float DefaultReach = 0.56f;
        public const float MinReachUse = 0.5f;
        public const float MinRadius = 0.2f;

        /// <summary>
        /// Raio do arco numa direção (graus; 0 = frente, negativo = esquerda, positivo = direita): o alcance
        /// naquela direção vezes <see cref="reachUse"/>. Entre a frente e cada lado, o alcance é interpolado,
        /// então quem alcança menos de um lado tem as teclas daquele lado mais perto.
        /// </summary>
        public float RadiusAt(float angle)
        {
            var a = Mathf.Clamp(angle, -90f, 90f);
            var reach = a < 0f
                ? Mathf.Lerp(reachForward, reachLeft, -a / 90f)
                : Mathf.Lerp(reachForward, reachRight, a / 90f);
            return Mathf.Max(MinRadius, reach * reachUse);
        }

        /// <summary>Menor raio do arco entre as direções (usado para manter as teclas separadas).</summary>
        public float MinRadiusInArc => Mathf.Min(RadiusAt(-arcAngle * 0.5f), RadiusAt(0f), RadiusAt(arcAngle * 0.5f));

        /// <summary>Distância mínima entre os centros de duas teclas vizinhas (tecla estreita + espaço), em metros.</summary>
        public const float MinKeySpacing = 0.06f;

        /// <summary>Menor abertura, em graus, que mantém as teclas separadas num arco com esse raio.</summary>
        public static float MinArcFor(int keys, float radius)
        {
            if (keys < 2 || radius <= 0f)
                return MinArcAngle;
            var halfChord = Mathf.Min(1f, MinKeySpacing / (2f * radius));
            var step = 2f * Mathf.Asin(halfChord) * Mathf.Rad2Deg;
            return step * (keys - 1);
        }

        public SessionConfig Clone() => (SessionConfig)MemberwiseClone();

        /// <summary>Corrige valores fora dos limites (por exemplo vindos de um arquivo ou do menu).</summary>
        public void Validate()
        {
            keyCount = Mathf.Clamp(keyCount, MinKeys, MaxKeys);
            if (Array.IndexOf(AllowedBeatsPerSegment, beatsPerSegment) < 0)
                beatsPerSegment = 4;
            tempo = Mathf.Clamp(tempo, 0.5f, 1.5f);
            pressDepth = Mathf.Clamp(pressDepth, 0.005f, 0.04f);
            reachForward = Mathf.Clamp(reachForward, MinReach, MaxReach);
            reachLeft = Mathf.Clamp(reachLeft, MinReach, MaxReach);
            reachRight = Mathf.Clamp(reachRight, MinReach, MaxReach);
            reachUse = Mathf.Clamp(reachUse, MinReachUse, 1f);
            // O arco precisa ser aberto o bastante para as teclas não se encostarem.
            arcAngle = Mathf.Clamp(arcAngle, MinArcAngle, MaxArcAngle);
            arcAngle = Mathf.Clamp(Mathf.Max(arcAngle, MinArcFor(keyCount, MinRadiusInArc)), MinArcAngle, MaxArcAngle);
            keyTilt = Mathf.Clamp(keyTilt, 0f, MaxKeyTilt);
            maxBelowHead = Mathf.Clamp(maxBelowHead, 0.2f, 0.9f);
            // Limite de segurança: as teclas nunca descem além dele.
            keyboardBelowHead = Mathf.Clamp(keyboardBelowHead, 0.1f, maxBelowHead);
        }
    }

    /// <summary>A sessão em andamento. O menu preenche, o jogo e o prontuário leem.</summary>
    public static class Session
    {
        static SessionConfig s_Current = new SessionConfig();

        public static SessionConfig Current
        {
            get => s_Current;
            set
            {
                s_Current = value ?? new SessionConfig();
                s_Current.Validate();
                Changed?.Invoke(s_Current);
            }
        }

        /// <summary>Disparado quando a configuração é trocada ou alterada via <see cref="NotifyChanged"/>.</summary>
        public static event Action<SessionConfig> Changed;

        public static void NotifyChanged()
        {
            s_Current.Validate();
            Changed?.Invoke(s_Current);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            // Com "Enter Play Mode" sem domain reload, estáticos sobrevivem entre execuções.
            s_Current = new SessionConfig();
            Changed = null;
        }
    }
}
