using UnityEngine;

// Lleva el barco de Punto A a Punto B esquivando rocas, SIN tocar ControladorLQI.
// ControladorLQI sigue calculando altura/pitch/velocidad exactamente igual que antes
// y sigue avanzando con transform.Translate(Vector3.right * velocidad * dt, Space.Self)
// -- es decir, avanza sobre SU PROPIO eje local +X. Este script solo gira ese eje
// (el rumbo/yaw) cada frame, combinando "ir hacia B" con "alejarse de las rocas
// cercanas". Corre en LateUpdate, que siempre pasa DESPUES del FixedUpdate de
// ControladorLQI en el mismo frame, asi que nunca se pisan entre si sin importar
// el orden de scripts.
public class MoverEntrePuntos : MonoBehaviour
{
    public enum ComportamientoAlLlegar { Detener, Rebotar, ReiniciarEnA }

    [Header("Ruta")]
    public Transform puntoA;
    public Transform puntoB;

    [Header("Al llegar a destino")]
    public ComportamientoAlLlegar alLlegar = ComportamientoAlLlegar.Rebotar;
    public float distanciaLlegada = 8f;

    [Header("Esquive de Rocas")]
    [Tooltip("Las rocas generadas por GeneradorRocas quedan automaticamente en este layer (9).")]
    public LayerMask capaRocas = 1 << 9;
    [Tooltip("Que tan lejos adelante 'mira' el barco para detectar rocas")]
    public float distanciaDeteccion = 70f;
    [Tooltip("Radio del cono de deteccion (mas ancho = esquiva mas anticipado)")]
    public float radioDeteccion = 22f;
    [Tooltip("Cuanto pesa esquivar rocas frente a seguir directo hacia B (mas alto = esquiva mas brusco)")]
    public float fuerzaEsquive = 6f;
    [Tooltip("Grados por segundo que puede girar el barco (limite realista de timon)")]
    public float velocidadGiroMaxima = 45f;

    [Header("Barrera Fisica de Emergencia")]
    [Tooltip("El barco es kinematico y se mueve por Transform, asi que NUNCA es detenido por colliders " +
             "automaticamente -- si el giro no alcanza a tiempo, lo atraviesa. Esto es una red de seguridad: " +
             "cada frame revisa si el barco quedo encimado con una roca y lo empuja hacia afuera a la fuerza.")]
    public bool activarBarreraFisica = true;
    public float radioCascoBarco = 3f;

    [Header("Debug")]
    public bool logDebug = true;
    public bool dibujarGizmos = true;

    [Header("Eje de Avance (IMPORTANTE)")]
    [Tooltip("ControladorLQI mueve el barco con Translate(Vector3.right * ...), o sea sobre el eje LOCAL +X. " +
             "Deja esto en EjeX para que coincida. Si tu barco viaja rotado 90 grados respecto a la ruta " +
             "A-B, prueba cambiar a EjeZ (puede pasar segun como haya quedado orientado el modelo FBX importado).")]
    public EjeAvance ejeAvance = EjeAvance.EjeX;
    public enum EjeAvance { EjeX, EjeZ }

    private Transform destinoActual;
    private bool yaLlego = false;
    private Vector3 ultimaDireccionDeseada = Vector3.forward;

    void Start()
    {
        if (puntoA == null || puntoB == null)
        {
            Debug.LogWarning("MoverEntrePuntos: asigna 'Punto A' y 'Punto B' en el Inspector.");
            enabled = false;
            return;
        }

        transform.position = puntoA.position;
        destinoActual = puntoB;

        Vector3 rumboInicial = (destinoActual.position - transform.position);
        rumboInicial.y = 0f;
        if (rumboInicial.sqrMagnitude > 0.0001f)
        {
            transform.eulerAngles = new Vector3(0f, CalcularYawParaDireccion(rumboInicial.normalized), 0f);
        }
    }

    void LateUpdate()
    {
        if (destinoActual == null) return;

        ComprobarLlegada();
        if (yaLlego && alLlegar == ComportamientoAlLlegar.Detener) return;

        Vector3 direccionDeseada = CalcularRumbo();

        float yawDeseado = CalcularYawParaDireccion(direccionDeseada);
        float pasoMaximo = velocidadGiroMaxima * Time.deltaTime;

        Vector3 eulerActual = transform.eulerAngles;
        float nuevoYaw = Mathf.MoveTowardsAngle(eulerActual.y, yawDeseado, pasoMaximo);
        transform.eulerAngles = new Vector3(eulerActual.x, nuevoYaw, eulerActual.z);

        if (activarBarreraFisica) AplicarBarreraFisica();
    }

    // Red de seguridad: si el steering no giro a tiempo y el barco quedo encimado con una roca,
    // esto lo empuja hacia afuera a la fuerza para que nunca se vea atravesando el mesh.
    void AplicarBarreraFisica()
    {
        Collider[] solapadas = Physics.OverlapSphere(transform.position, radioCascoBarco, capaRocas);
        if (solapadas.Length == 0) return;

        Vector3 empujeTotal = Vector3.zero;
        foreach (Collider roca in solapadas)
        {
            Vector3 puntoCercano = roca.bounds.ClosestPoint(transform.position);
            Vector3 direccionEmpuje = transform.position - puntoCercano;
            direccionEmpuje.y = 0f;

            float penetracion = radioCascoBarco - direccionEmpuje.magnitude;
            if (direccionEmpuje.sqrMagnitude < 0.0001f)
            {
                // el centro del barco cayo justo dentro de la roca: empuja en la direccion opuesta al avance
                direccionEmpuje = -DireccionAvance();
                penetracion = radioCascoBarco;
            }

            empujeTotal += direccionEmpuje.normalized * Mathf.Max(penetracion, 0f);
        }

        transform.position += empujeTotal;

        if (logDebug) Debug.Log($"MoverEntrePuntos: barrera fisica activada, empujando {empujeTotal.magnitude:F2}m fuera de {solapadas.Length} roca(s).");
    }

    // Convierte una direccion deseada (mundo, XZ) en el angulo Y que hace que el EJE DE AVANCE
    // real del barco (X o Z, segun 'ejeAvance') apunte hacia esa direccion -- no el "forward" generico.
    float CalcularYawParaDireccion(Vector3 direccion)
    {
        float yawParaForward = Mathf.Atan2(direccion.x, direccion.z) * Mathf.Rad2Deg; // esto es lo que haria LookRotation (alinea +Z)
        return (ejeAvance == EjeAvance.EjeZ) ? yawParaForward : yawParaForward - 90f; // si avanza por +X, hay que restar 90
    }

    // Devuelve la direccion "hacia adelante" real del barco segun el eje configurado
    Vector3 DireccionAvance()
    {
        return (ejeAvance == EjeAvance.EjeZ) ? transform.forward : transform.right;
    }

    Vector3 CalcularRumbo()
    {
        Vector3 haciaDestino = destinoActual.position - transform.position;
        haciaDestino.y = 0f;
        Vector3 seek = haciaDestino.sqrMagnitude > 0.0001f ? haciaDestino.normalized : ultimaDireccionDeseada;

        Vector3 avanceActual = DireccionAvance();
        Vector3 centroDeteccion = transform.position + avanceActual * (distanciaDeteccion * 0.5f);
        Collider[] rocasCercanas = Physics.OverlapSphere(centroDeteccion, radioDeteccion, capaRocas);

        if (logDebug && Time.frameCount % 60 == 0)
        {
            Debug.Log($"MoverEntrePuntos: {rocasCercanas.Length} roca(s) detectada(s) en el cono de vision.");
        }

        Vector3 avoid = Vector3.zero;
        foreach (Collider roca in rocasCercanas)
        {
            Vector3 haciaRoca = roca.bounds.ClosestPoint(transform.position) - transform.position;
            float distancia = haciaRoca.magnitude;
            if (distancia < 0.01f || distancia > distanciaDeteccion) continue;

            float productoAdelante = Vector3.Dot(avanceActual, haciaRoca.normalized);
            if (productoAdelante < 0.15f) continue;

            Vector3 repulsion = -haciaRoca;
            repulsion.y = 0f;
            float peso = 1f - Mathf.Clamp01(distancia / distanciaDeteccion);
            avoid += repulsion.normalized * peso * peso;
        }

        Vector3 rumboFinal = seek + avoid * fuerzaEsquive;
        rumboFinal.y = 0f;

        if (rumboFinal.sqrMagnitude < 0.0001f) rumboFinal = seek;

        ultimaDireccionDeseada = rumboFinal.normalized;
        return ultimaDireccionDeseada;
    }

    void ComprobarLlegada()
    {
        float distancia = Vector3.Distance(
            new Vector3(transform.position.x, 0, transform.position.z),
            new Vector3(destinoActual.position.x, 0, destinoActual.position.z));

        if (distancia <= distanciaLlegada && !yaLlego)
        {
            yaLlego = true;
            if (logDebug) Debug.Log($"MoverEntrePuntos: llego a {destinoActual.name}.");

            switch (alLlegar)
            {
                case ComportamientoAlLlegar.Rebotar:
                    destinoActual = (destinoActual == puntoB) ? puntoA : puntoB;
                    yaLlego = false;
                    break;

                case ComportamientoAlLlegar.ReiniciarEnA:
                    transform.position = puntoA.position;
                    destinoActual = puntoB;
                    yaLlego = false;
                    break;

                case ComportamientoAlLlegar.Detener:
                    break;
            }
        }
        else if (distancia > distanciaLlegada)
        {
            yaLlego = false;
        }
    }

    void OnDrawGizmosSelected()
    {
        if (!dibujarGizmos) return;
        Gizmos.color = Color.yellow;
        Vector3 avance = Application.isPlaying ? DireccionAvance() : ((ejeAvance == EjeAvance.EjeZ) ? transform.forward : transform.right);
        Vector3 centro = transform.position + avance * (distanciaDeteccion * 0.5f);
        Gizmos.DrawWireSphere(centro, radioDeteccion);

        if (puntoA != null && puntoB != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(puntoA.position, puntoB.position);
        }
    }
}