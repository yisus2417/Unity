using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class FoilSpray : MonoBehaviour
{
    [Header("Puntos de Contacto de los Foils")]
    public Transform[] foilTips;

    [Header("Sistema de Particulas")]
    public ParticleSystem sprayPrefab;

    [Header("Ajustes")]
    public float minSpeedForSpray = 1.5f;
    public float maxSpeed = 12f;
    public float minEmissionRate = 20f;
    public float maxEmissionRate = 400f;
    public float minParticleSize = 0.02f;
    public float maxParticleSize = 0.08f;
    public float minParticleSpeed = 1.5f;
    public float maxParticleSpeed = 4f;

    private Rigidbody rb;
    private ParticleSystem[] sprayInstances;
    private Vector3 ultimaPosicion;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        sprayInstances = new ParticleSystem[foilTips.Length];
        ultimaPosicion = transform.position;

        for (int i = 0; i < foilTips.Length; i++)
        {
            if (foilTips[i] == null) continue;
            
            // Instanciamos la partícula
            sprayInstances[i] = Instantiate(sprayPrefab, foilTips[i].position, Quaternion.identity, foilTips[i]);
            
            // Forzamos el encendido del sistema por si estaba apagado en el prefab
            sprayInstances[i].Play(); 
        }
    }

    // Usamos LateUpdate para garantizar que se ejecute DESPUÉS de que el UDPReceiver movió el barco
    void LateUpdate()
    {
        if (rb == null) return;

        float velocidadReal = (transform.position - ultimaPosicion).magnitude / Time.deltaTime;
        ultimaPosicion = transform.position;

        float speedT = Mathf.InverseLerp(minSpeedForSpray, maxSpeed, velocidadReal);

        for (int i = 0; i < sprayInstances.Length; i++)
        {
            if (sprayInstances[i] == null) continue;

            var emission = sprayInstances[i].emission;
            var main = sprayInstances[i].main;

            if (velocidadReal < minSpeedForSpray)
            {
                emission.rateOverTime = 0f;
                continue;
            }

            // Aplicamos los valores calculados
            emission.rateOverTime = Mathf.Lerp(minEmissionRate, maxEmissionRate, speedT);
            main.startSize = Mathf.Lerp(minParticleSize, maxParticleSize, speedT);
            main.startSpeed = Mathf.Lerp(minParticleSpeed, maxParticleSpeed, speedT);
        }
    }
}