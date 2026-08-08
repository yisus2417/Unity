using UnityEngine;

// Simula el mismo lazo cerrado LQI de tu script de MATLAB, pero corriendo
// nativamente en Unity con integracion RK4 cada FixedUpdate. No necesita
// MATLAB, Simulink ni UDP -- todo el calculo pasa aqui.
//
// Las matrices A_cl (8x8) y B_cl (8x4) ya fueron resueltas a partir de tus
// matrices A, B, E, C_track, Q_lqi y R_lqi (equivalente a lo que hace lqi()
// en MATLAB). Estado aumentado: [Altura, Vel_Z, Pitch, Vel_Pitch, Vel_Avance,
// integrador_Altura, integrador_Pitch, integrador_Velocidad].
[RequireComponent(typeof(Rigidbody))]
public class ControladorLQI : MonoBehaviour
{
    [Header("Objeto a controlar")]
    public Transform yateTransform;

    [Header("Offset visual (igual que antes)")]
    public float offsetAltura = -1.0f;
    public float velocidadAvanceVisual = 0f; // el avance real ya lo controla el LQI (estado Vel_Avance)

    [Header("Referencias (setpoints), igual que tu script")]
    public float refAltura = 0.8f;
    public float tiempoEscalonAltura = 10f;
    public float refPitch = 0f;
    public float refVelocidad = 25f;
    public float tiempoEscalonVelocidad = 2f;

    [Header("Perturbacion de olas")]
    public float amplitudOla = 0.4f;
    public float frecuenciaOlaHz = 0.5f;

    [Header("Debug")]
    public bool logDebug = true;

    // Estado aumentado: 5 fisicos + 3 integradores
    private double[] x = new double[8];
    private double tiempoSimulado = 0.0;
    private Rigidbody rb;

    // --- A_cl (8x8), resuelto a partir de tu Q_lqi/R_lqi via ecuacion de Riccati ---
    private static readonly double[,] Acl = new double[8, 8]
    {
        {    0.000000,     1.000000,     0.000000,     0.000000,     0.000000,     0.000000,     0.000000,     0.000000 },
        { -414.290400,   -53.318810,    -0.385296,    -0.111950,    -8.822939,  1420.294000,    -0.048793,    62.314440 },
        {    0.000000,     0.000000,     0.000000,     1.000000,     0.000000,     0.000000,     0.000000,     0.000000 },
        {   -0.093721,    -0.028531,  -368.437200,   -34.998160,     0.018002,     0.015228,  1581.139000,    -0.049736 },
        {   -8.522065,    -0.998889,    -0.012358,     0.008695,   -69.883070,    31.213400,     0.138999,   446.668600 },
        {   -1.000000,     0.000000,     0.000000,     0.000000,     0.000000,     0.000000,     0.000000,     0.000000 },
        {    0.000000,     0.000000,    -1.000000,     0.000000,     0.000000,     0.000000,     0.000000,     0.000000 },
        {    0.000000,     0.000000,     0.000000,     0.000000,    -1.000000,     0.000000,     0.000000,     0.000000 },
    };

    // --- B_cl (8x4): columnas = [Ref_Altura, Ref_Pitch, Ref_Velocidad, Ola] ---
    private static readonly double[,] Bcl = new double[8, 4]
    {
        { 0, 0, 0,  0.0 },
        { 0, 0, 0,  2.0 },
        { 0, 0, 0,  0.0 },
        { 0, 0, 0,  1.0 },
        { 0, 0, 0, -0.5 },
        { 1, 0, 0,  0.0 },
        { 0, 1, 0,  0.0 },
        { 0, 0, 1,  0.0 },
    };

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        // --- EL ARREGLO ESTÁ AQUÍ ---
        // Si olvidaste arrastrar el barco en el Inspector, el código se auto-asigna a sí mismo
        if (yateTransform == null)
        {
            yateTransform = this.transform; 
            Debug.Log("¡El script se ha auto-asignado al yate exitosamente!");
        }
    }

    void FixedUpdate()
    {
        double dt = Time.fixedDeltaTime;

        // --- Vector de entradas u(t), igual que tu bucle U_in ---
        double uAltura = (tiempoSimulado >= tiempoEscalonAltura) ? refAltura : 0.0;
        double uPitch = refPitch;
        double uVelocidad = (tiempoSimulado >= tiempoEscalonVelocidad) ? refVelocidad : 0.0;
        double uOla = amplitudOla * System.Math.Sin(frecuenciaOlaHz * 2.0 * System.Math.PI * tiempoSimulado);
        double[] u = { uAltura, uPitch, uVelocidad, uOla };

        // --- Integracion RK4 de dx/dt = Acl*x + Bcl*u ---
        double[] k1 = Deriv(x, u);
        double[] x2 = SumaEscalada(x, k1, dt / 2.0);
        double[] k2 = Deriv(x2, u);
        double[] x3 = SumaEscalada(x, k2, dt / 2.0);
        double[] k3 = Deriv(x3, u);
        double[] x4 = SumaEscalada(x, k3, dt);
        double[] k4 = Deriv(x4, u);

        for (int i = 0; i < 8; i++)
        {
            x[i] += (dt / 6.0) * (k1[i] + 2.0 * k2[i] + 2.0 * k3[i] + k4[i]);
        }

        tiempoSimulado += dt;

        float altura = (float)x[0];
        float pitch = (float)x[2];
        float velocidad = (float)x[4];

        if (logDebug && Time.frameCount % 30 == 0) // cada ~0.5s a 60fps, para no saturar la consola
        {
            Debug.Log($"t={tiempoSimulado:F1}s  Altura={altura:F4}  Pitch={pitch:F4}  Velocidad={velocidad:F4}");
        }

        AplicarAlYate(altura, pitch, velocidad, dt);
    }

    void AplicarAlYate(float altura, float pitch, float velocidad, double dt)
    {
        if (yateTransform == null) return;

        // Avanza segun la velocidad real que calculo el LQI (Surge)
        yateTransform.Translate(Vector3.right * velocidad * (float)dt);

        Vector3 pos = yateTransform.position;
        pos.y = altura + offsetAltura;
        yateTransform.position = pos;

        Vector3 rot = yateTransform.eulerAngles;
        rot.x = pitch * Mathf.Rad2Deg;
        yateTransform.eulerAngles = rot;
    }

    double[] Deriv(double[] estado, double[] entrada)
    {
        double[] resultado = new double[8];
        for (int i = 0; i < 8; i++)
        {
            double suma = 0.0;
            for (int j = 0; j < 8; j++) suma += Acl[i, j] * estado[j];
            for (int j = 0; j < 4; j++) suma += Bcl[i, j] * entrada[j];
            resultado[i] = suma;
        }
        return resultado;
    }

    double[] SumaEscalada(double[] baseVec, double[] delta, double escala)
    {
        double[] resultado = new double[8];
        for (int i = 0; i < 8; i++) resultado[i] = baseVec[i] + delta[i] * escala;
        return resultado;
    }
}
