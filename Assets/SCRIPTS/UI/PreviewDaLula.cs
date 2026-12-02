using UnityEngine;

// Mostra a lula girando (de verdade, em 3D) na tela de escolha de personagem.
// Faz uma cópia do jogador bem longe do mapa, tira os scripts dela e
// "filma" com uma câmera só dela, numa imagem (RenderTexture) que a tela desenha.
public class PreviewDaLula : MonoBehaviour
{
    const int CAMADA = 30;   // camada que só a câmera da prévia enxerga

    public RenderTexture Imagem { get; private set; }

    GameObject copia;
    Camera cam;
    int corAtual = -1;

    public static PreviewDaLula Criar()
    {
        GameObject jogador = GameObject.FindGameObjectWithTag("Player");
        if (jogador == null) return null;

        GameObject raiz = new GameObject("PreviewDaLula");
        PreviewDaLula p = raiz.AddComponent<PreviewDaLula>();
        p.Montar(jogador);
        return p;
    }

    void Montar(GameObject jogador)
    {
        Vector3 longe = new Vector3(0f, -3000f, 0f);
        transform.position = longe;

        // copia dentro de um "pai" desligado: assim os scripts da cópia nem chegam a rodar
        GameObject desligado = new GameObject("copia");
        desligado.SetActive(false);
        desligado.transform.SetParent(transform, false);
        copia = Instantiate(jogador, desligado.transform);
        copia.name = "LulaDaPrevia";

        // deixa só o visual (malha + animação)
        foreach (MonoBehaviour m in copia.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(m);
        foreach (Camera c in copia.GetComponentsInChildren<Camera>(true)) DestroyImmediate(c.gameObject);
        foreach (Light l in copia.GetComponentsInChildren<Light>(true)) DestroyImmediate(l.gameObject);
        foreach (AudioListener a in copia.GetComponentsInChildren<AudioListener>(true)) DestroyImmediate(a);
        foreach (AudioSource a in copia.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
        foreach (CharacterController c in copia.GetComponentsInChildren<CharacterController>(true)) DestroyImmediate(c);
        foreach (Rigidbody r in copia.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(r);
        foreach (Collider c in copia.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (Transform t in copia.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = CAMADA;

        copia.transform.localPosition = Vector3.zero;
        copia.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // olhando pra câmera
        copia.transform.localScale = jogador.transform.lossyScale;

        // a animação continua mesmo com o jogo "congelado" no menu
        foreach (Animator a in copia.GetComponentsInChildren<Animator>(true)) a.updateMode = AnimatorUpdateMode.UnscaledTime;

        desligado.SetActive(true);

        // câmera que só enxerga a lula
        Bounds b = Limites(copia);
        GameObject camObj = new GameObject("CameraDaPrevia");
        camObj.transform.SetParent(transform, false);
        cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.cullingMask = 1 << CAMADA;
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        cam.enabled = false;   // a gente manda filmar na hora certa (Render)

        float tamanho = Mathf.Max(b.size.x, b.size.y, b.size.z);
        float distancia = tamanho / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.75f;
        camObj.transform.position = b.center + new Vector3(0f, tamanho * 0.15f, -distancia);
        camObj.transform.LookAt(b.center);

        Imagem = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
        Imagem.antiAliasing = 4;
        cam.targetTexture = Imagem;

        // luz própria, pra a lula aparecer bonita mesmo no modo noite
        GameObject luzObj = new GameObject("LuzDaPrevia");
        luzObj.transform.SetParent(transform, false);
        luzObj.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
        Light luz = luzObj.AddComponent<Light>();
        luz.type = LightType.Directional;
        luz.intensity = 0.9f;
        luz.cullingMask = 1 << CAMADA;
    }

    static Bounds Limites(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 2f);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    public void MostrarCor(int indice)
    {
        if (indice == corAtual || copia == null) return;
        corAtual = indice;
        Personagens.AplicarCor(copia, indice);
    }

    void LateUpdate()
    {
        if (copia == null || cam == null) return;

        // gira devagar, como numa vitrine
        copia.transform.Rotate(0f, 40f * Time.unscaledDeltaTime, 0f, Space.World);

        // filma sem a neblina (o modo noite deixaria a prévia escura)
        bool neblina = RenderSettings.fog;
        RenderSettings.fog = false;
        cam.Render();
        RenderSettings.fog = neblina;
    }

    void OnDestroy()
    {
        if (Imagem != null) Imagem.Release();
    }
}
