using UnityEngine;

// Coloca este script en el objeto de agua (el mismo Plane/Mesh que usa Water_Altiplano.shader).
// Los valores deben coincidir EXACTAMENTE con el material del agua para que
// la altura calculada aqui coincida con la que se ve en el shader.
public class WaterHeightSampler : MonoBehaviour
{
    [Header("Debe coincidir con el material Water_Altiplano")]
    public float waveScale = 8f;
    public float waveSpeed = 1f;
    public float waveHeight = 0.08f;
    public float chopFrequency = 25f;

    public static WaterHeightSampler Instance;

    void Awake()
    {
        Instance = this;
    }

    public float GetHeightAt(Vector3 worldPos)
    {
        float t = Time.time;
        Vector2 p = new Vector2(worldPos.x, worldPos.z) / waveScale;

        float h = 0f;
        h += Wave(p, t, chopFrequency * 1.0f, waveSpeed * 1.3f, waveHeight * 0.5f, new Vector2(1.0f, 0.4f).normalized);
        h += Wave(p, t, chopFrequency * 1.7f, waveSpeed * 1.9f, waveHeight * 0.3f, new Vector2(-0.6f, 1.0f).normalized);
        h += Wave(p, t, chopFrequency * 2.3f, waveSpeed * 2.4f, waveHeight * 0.2f, new Vector2(0.3f, -0.9f).normalized);

        return h;
    }

    float Wave(Vector2 pos, float time, float freq, float speed, float amp, Vector2 dir)
    {
        return Mathf.Sin(Vector2.Dot(pos, dir) * freq + time * speed) * amp;
    }
}

// Uso opcional: en el script de los foils, cada frame:
//   float waterY = WaterHeightSampler.Instance.GetHeightAt(foilTip.position);
//   Ajusta la posicion Y del casco para que la punta del foil quede justo en waterY.
