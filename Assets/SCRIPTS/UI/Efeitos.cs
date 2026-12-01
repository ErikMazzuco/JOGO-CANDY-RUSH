using UnityEngine;

// Efeitos rápidos que qualquer script pode chamar:
//   Efeitos.Tremer(forca, duracao)          -> chacoalha a câmera
//   Efeitos.Explosao(posicao, cor1, cor2)   -> estouro de confetes de doce
// As partículas são criadas por código, então não precisa de prefab nenhum.
public static class Efeitos
{
    static Material material;
    static bool procurouMaterial;

    public static void Tremer(float forca, float duracao)
    {
        if (CameraDoJogo.Atual != null) CameraDoJogo.Atual.Tremer(forca, duracao);
    }

    public static void Explosao(Vector3 posicao, Color cor1, Color cor2,
                                int quantidade = 20, float velocidade = 6f, float tamanho = 0.35f)
    {
        GameObject go = new GameObject("Efeito_Explosao");
        go.transform.position = posicao;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);   // precisa estar parado pra configurar

        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(velocidade * 0.4f, velocidade);
        main.startSize = new ParticleSystem.MinMaxCurve(tamanho * 0.5f, tamanho);
        main.startColor = new ParticleSystem.MinMaxGradient(cor1, cor2);
        main.gravityModifier = 1.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = quantidade;
        main.stopAction = ParticleSystemStopAction.Destroy;   // se apaga sozinho no final

        ParticleSystem.EmissionModule emissao = ps.emission;
        emissao.rateOverTime = 0f;
        emissao.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)quantidade) });

        ParticleSystem.ShapeModule forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Sphere;
        forma.radius = 0.3f;

        // vão diminuindo até sumir
        ParticleSystem.SizeOverLifetimeModule tamanhoNoTempo = ps.sizeOverLifetime;
        tamanhoNoTempo.enabled = true;
        tamanhoNoTempo.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ParticleSystemRenderer render = go.GetComponent<ParticleSystemRenderer>();
        render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        render.receiveShadows = false;
        Material m = PegarMaterial();
        if (m != null) render.sharedMaterial = m;

        ps.Play();
    }

    // material de bolinha macia, criado uma vez só
    static Material PegarMaterial()
    {
        if (procurouMaterial) return material;
        procurouMaterial = true;

        Shader shader = Shader.Find("Sprites/Default");   // sempre vem junto no build
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) return null;

        material = new Material(shader);
        material.mainTexture = CriarBolinha(32);
        return material;
    }

    static Texture2D CriarBolinha(int tamanho)
    {
        Texture2D t = new Texture2D(tamanho, tamanho, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        float centro = (tamanho - 1) / 2f;
        for (int y = 0; y < tamanho; y++)
        {
            for (int x = 0; x < tamanho; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(centro, centro)) / centro;
                float a = Mathf.Clamp01((1f - d) * 3f);   // borda suave
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        t.Apply();
        return t;
    }
}
