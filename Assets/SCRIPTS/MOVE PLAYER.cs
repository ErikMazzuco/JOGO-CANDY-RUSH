
using UnityEngine;


[RequireComponent(typeof(CharacterController))]
public class RunnerController : MonoBehaviour
{
    [Header("Corrida")]
    public float forwardSpeed = 8f;

    [Header("Pistas")]
    public float laneDistance = 3f;
    public float laneChangeSpeed = 10f;

    [Header("Pulo")]
    public float jumpHeight = 2f;
    public float gravity = -20f;

    [Tooltip("Se apertar o pulo um pouquinho ANTES de encostar no chão, ele pula assim que encostar (em segundos).")]
    public float tempoDeBufferDoPulo = 0.15f;
    [Tooltip("Ainda dá pra pular um pouquinho DEPOIS de sair da borda (em segundos).")]
    public float tempoDeCoyote = 0.12f;
    [Tooltip("Multiplica a gravidade na descida: a queda fica mais rápida e o pulo menos 'flutuante'.")]
    public float gravidadeNaQueda = 1.5f;
    [Tooltip("Se ligado, soltar o pulo cedo faz um pulo mais baixo.")]
    public bool puloVariavel = false;
    public float gravidadePuloCurto = 2f;

    [Header("Rolar / abaixar (S ou seta pra baixo)")]
    public float duracaoDoRolar = 0.75f;
    [Range(0.3f, 1f)] public float alturaRolando = 0.5f;   // 0.5 = fica com metade da altura
    public float velocidadeDeDescida = 30f;                // apertar S no ar faz cair rápido

    public bool Rolando { get { return rolando; } }

    private CharacterController controller;
    private PlayerSons playerSons;
    private int currentLane = 1; // 0 = esquerda, 1 = centro, 2 = direita
    private float startX;
    private float verticalVelocity;

    private float ultimoPedidoDePulo = -10f;
    private float ultimaVezNoChao = -10f;

    private bool rolando;
    private bool rolarAoPousar;
    private float fimDoRolar;
    private float achatado;            // 0 = em pé, 1 = totalmente abaixado
    private Vector3 escalaOriginal;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        playerSons = GetComponent<PlayerSons>();
        startX = transform.position.x;
        escalaOriginal = transform.localScale;
    }

    void Update()
    {
        // contagem, pausa ou fim de jogo: não mexe
        if (!ControleDoJogo.PodeJogar) return;

        bool noChao = controller.isGrounded;
        if (noChao) ultimaVezNoChao = Time.time;

        // Trocar de pista
        if (Input.GetKeyDown(KeyCode.A) ||
            Input.GetKeyDown(KeyCode.LeftArrow))
        {
            if (currentLane > 0)
            {
                currentLane--;
                TocarLateral();
            }
        }

        if (Input.GetKeyDown(KeyCode.D) ||
            Input.GetKeyDown(KeyCode.RightArrow))
        {
            if (currentLane < 2)
            {
                currentLane++;
                TocarLateral();
            }
        }

        // Pedir pulo (fica "guardado" por um instante: buffer)
        if (Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.W) ||
            Input.GetKeyDown(KeyCode.UpArrow))
        {
            ultimoPedidoDePulo = Time.time;
        }

        // Rolar / abaixar
        if (Input.GetKeyDown(KeyCode.S) ||
            Input.GetKeyDown(KeyCode.DownArrow))
        {
            if (noChao)
            {
                ComecarARolar();
            }
            else
            {
                // no ar: desce rápido e rola quando encostar no chão
                verticalVelocity = Mathf.Min(verticalVelocity, -velocidadeDeDescida);
                rolarAoPousar = true;
            }
        }

        if (noChao && rolarAoPousar)
        {
            rolarAoPousar = false;
            ComecarARolar();
        }

        if (noChao && verticalVelocity < 0)
            verticalVelocity = -2f;

        // Pular (com buffer e coyote time)
        bool pediuHaPouco = Time.time - ultimoPedidoDePulo <= tempoDeBufferDoPulo;
        bool podePular = Time.time - ultimaVezNoChao <= tempoDeCoyote && verticalVelocity <= 0f;
        if (pediuHaPouco && podePular)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            ultimoPedidoDePulo = -10f;
            ultimaVezNoChao = -10f;
            rolando = false;
            rolarAoPousar = false;
            if (playerSons != null) playerSons.TocarPulo();
        }

        // Gravidade (mais forte na descida)
        float g = gravity;
        if (verticalVelocity < 0f)
            g *= gravidadeNaQueda;
        else if (puloVariavel && !Input.GetKey(KeyCode.Space) && !Input.GetKey(KeyCode.W) && !Input.GetKey(KeyCode.UpArrow))
            g *= gravidadePuloCurto;
        verticalVelocity += g * Time.deltaTime;

        AtualizarRolar();

        // Posição desejada na pista
        float targetX = startX + (currentLane - 1) * laneDistance;

        // Movimento lateral suave
        float differenceX = targetX - transform.position.x;
        float moveX = differenceX * laneChangeSpeed;

        // Correr para frente, trocar de pista e pular
        Vector3 movement = new Vector3(
            moveX,
            verticalVelocity,
            forwardSpeed
        );

        controller.Move(movement * Time.deltaTime);
    }

    void ComecarARolar()
    {
        if (!rolando) TocarLateral();
        rolando = true;
        fimDoRolar = Time.time + duracaoDoRolar;
    }

    // "Achata" o jogador. O Character Controller acompanha a escala,
    // então a colisão também fica mais baixa e dá pra passar por baixo das coisas.
    void AtualizarRolar()
    {
        // acabou o tempo? só levanta se não tiver nada em cima
        if (rolando && Time.time >= fimDoRolar && !TemAlgoEmCima())
            rolando = false;

        achatado = Mathf.MoveTowards(achatado, rolando ? 1f : 0f, Time.deltaTime * 10f);
        float k = Mathf.SmoothStep(0f, 1f, achatado);

        float largura = 1f + 0.1f * k;
        float altura = 1f - (1f - alturaRolando) * k;
        transform.localScale = new Vector3(escalaOriginal.x * largura,
                                           escalaOriginal.y * altura,
                                           escalaOriginal.z * largura);
    }

    bool TemAlgoEmCima()
    {
        // do meio do jogador (abaixado) até onde a cabeça fica quando está em pé
        float topoEmPe = transform.position.y + (controller.center.y + controller.height / 2f) * escalaOriginal.y;
        Vector3 origem = controller.bounds.center;
        float distancia = topoEmPe - origem.y;
        if (distancia <= 0f) return false;
        foreach (RaycastHit hit in Physics.RaycastAll(origem, Vector3.up, distancia, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(transform)) return true;   // ignora o próprio jogador
        }
        return false;
    }

    void TocarLateral()
    {
        if (playerSons != null) playerSons.TocarLateral();
    }
}
