using UnityEngine;

// Um doce que anda de um lado pro outro da pista (o GeradorDaPista coloca).
// Tem que passar na hora certa!
public class ObstaculoQueAnda : MonoBehaviour
{
    public float centroX;
    public float distancia = 3f;     // até onde vai pra cada lado (uma faixa)
    public float velocidade = 1.4f;  // quão rápido vai e volta

    float inicioX;
    float atraso;
    Rigidbody corpo;

    void Start()
    {
        inicioX = transform.position.x - centroX;   // o modelo pode não estar centralizado no pivô
        atraso = Random.Range(0f, Mathf.PI * 2f);

        // colisor que se mexe precisa de um Rigidbody "cinemático" (a física fica certinha)
        corpo = GetComponent<Rigidbody>();
        if (corpo == null) corpo = gameObject.AddComponent<Rigidbody>();
        corpo.isKinematic = true;
        corpo.useGravity = false;
        corpo.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void FixedUpdate()
    {
        float x = centroX + inicioX + Mathf.Sin(Time.time * velocidade + atraso) * distancia;
        Vector3 p = transform.position;
        corpo.MovePosition(new Vector3(x, p.y, p.z));
    }
}
