using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class BuoyancyFoil : MonoBehaviour
{
    [Header("Puntos de Flotacion (bajo el casco)")]
    [Tooltip("Como minimo 4, bien separados entre si (proa/popa/babor/estribor). NO los pongas juntos o pegados.")]
    public Transform[] puntosFlotacion;

    [Tooltip("Rigidez del resorte de flotacion. Mas alto = reacciona mas rapido pero mas riesgo de rebote.")]
    public float rigidezFlotacion = 4000f;

    [Tooltip("0 = sin amortiguar (rebota/oscila), 1 = criticamente amortiguado (sube suave, sin rebote). Deja en 1.")]
    [Range(0f, 2f)] public float amortiguacionFlotacion = 1f;

    [Header("Sustentacion de Foils")]
    public Transform[] foilTips;
    public float areaFoil = 0.5f;
    public float coeficienteSustentacion = 5f;
    public float profundidadSustentacionTotal = 0.35f;
    public float fuerzaMaximaPorFoil = 15000f; // limite de seguridad para que no "catapulte" el barco

    [Header("Estabilizacion (efecto quilla)")]
    [Tooltip("Mantiene el barco derecho. Sin esto, cualquier fuerza asimetrica lo hace girar sin control.")]
    public float fuerzaEstabilizacionRoll = 3000f;
    public float amortiguacionAngular = 800f;
    public float velocidadAngularMaxima = 2.5f; // rad/s, limite de seguridad anti-tirabuzon

    [Header("Centro de Masa")]
    [Tooltip("Offset local del centro de masa respecto al pivote del objeto. Bajarlo (Y negativo) da mucha mas estabilidad.")]
    public Vector3 centroDeMasaLocal = new Vector3(0f, -0.4f, 0f);

    [Header("Seguridad")]
    public float nivelAguaFallback = 0f;

    private Rigidbody rb;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = centroDeMasaLocal;
    }

    void FixedUpdate()
    {
        // ---------- FLOTACION (resorte-amortiguador, no un empujon seco) ----------
        foreach (Transform punto in puntosFlotacion)
        {
            if (punto == null) continue;

            float alturaAgua = ObtenerAlturaAgua(punto.position);
            float profundidad = alturaAgua - punto.position.y;

            if (profundidad > 0f)
            {
                Vector3 velocidadEnPunto = rb.GetPointVelocity(punto.position);

                // amortiguacion critica aproximada: c = amortiguacion * 2 * sqrt(k * m)
                float c = amortiguacionFlotacion * 2f * Mathf.Sqrt(rigidezFlotacion * rb.mass);

                float fuerza = profundidad * rigidezFlotacion - velocidadEnPunto.y * c;
                fuerza = Mathf.Max(fuerza, 0f); // el agua solo empuja hacia arriba, nunca hacia abajo

                rb.AddForceAtPosition(Vector3.up * fuerza, punto.position);
            }
        }

        // ---------- SUSTENTACION DE FOILS (con limite maximo) ----------
        foreach (Transform tip in foilTips)
        {
            if (tip == null) continue;

            float alturaAgua = ObtenerAlturaAgua(tip.position);
            float profundidad = alturaAgua - tip.position.y;

            if (profundidad > 0f)
            {
                float velocidad = rb.GetPointVelocity(tip.position).magnitude;
                float sustentacion = 0.5f * coeficienteSustentacion * areaFoil * velocidad * velocidad;

                float factorProfundidad = Mathf.Clamp01(profundidad / profundidadSustentacionTotal);
                sustentacion *= factorProfundidad;
                sustentacion = Mathf.Min(sustentacion, fuerzaMaximaPorFoil);

                rb.AddForceAtPosition(Vector3.up * sustentacion, tip.position);
            }
        }

        // ---------- ESTABILIZACION: mantiene el barco derecho (como una quilla) ----------
        Vector3 errorRoll = Vector3.Cross(transform.up, Vector3.up);
        rb.AddTorque(errorRoll * fuerzaEstabilizacionRoll);
        rb.AddTorque(-rb.angularVelocity * amortiguacionAngular);

        // ---------- LIMITE DE SEGURIDAD: evita que se vaya en tirabuzon aunque algo falle ----------
        if (rb.angularVelocity.magnitude > velocidadAngularMaxima)
        {
            rb.angularVelocity = rb.angularVelocity.normalized * velocidadAngularMaxima;
        }
    }

    float ObtenerAlturaAgua(Vector3 posicionMundo)
    {
        if (WaterHeightSampler.Instance != null)
        {
            return WaterHeightSampler.Instance.GetHeightAt(posicionMundo);
        }
        return nivelAguaFallback;
    }
}