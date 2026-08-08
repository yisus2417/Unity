#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

public class GeneradorEntornoAltiplano
{
    // ---------- MENU COMBINADO ----------
    [MenuItem("GameObject/3D Object/Entorno Altiplano/Todo (Terreno + Totora + Silueta)", false, 10)]
    static void CrearTodo()
    {
        GameObject contenedor = new GameObject("Entorno_Altiplano");
        CrearTerrenoInterno(contenedor.transform);
        CrearTotoraInterno(contenedor.transform);
        CrearSiluetaInterno(contenedor.transform);
        Selection.activeGameObject = contenedor;
        Debug.Log("Entorno del altiplano generado: terreno, totora y silueta lejana.");
    }

    [MenuItem("GameObject/3D Object/Entorno Altiplano/Terreno con Cerros", false, 11)]
    static void CrearSoloTerreno() => CrearTerrenoInterno(null);

    [MenuItem("GameObject/3D Object/Entorno Altiplano/Parches de Totora", false, 12)]
    static void CrearSoloTotora() => CrearTotoraInterno(null);

    [MenuItem("GameObject/3D Object/Entorno Altiplano/Silueta Lejana", false, 13)]
    static void CrearSoloSilueta() => CrearSiluetaInterno(null);

    // ============================================================
    // 1. TERRENO CON CERROS (radial: bajo en el centro donde va el agua, alto en el perimetro)
    // ============================================================
    static void CrearTerrenoInterno(Transform padre)
    {
        int resolucion = 513;
        float tamano = 4000f;
        float alturaMax = 260f;

        TerrainData data = new TerrainData();
        data.heightmapResolution = resolucion;
        data.size = new Vector3(tamano, alturaMax, tamano);

        float[,] alturas = new float[resolucion, resolucion];
        Vector2 centro = new Vector2(resolucion / 2f, resolucion / 2f);
        float radioMax = resolucion / 2f;

        for (int y = 0; y < resolucion; y++)
        {
            for (int x = 0; x < resolucion; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), centro) / radioMax; // 0 centro -> 1 borde
                float falloff = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 0.35f) / 0.65f)); // plano en el centro (lago)

                float ruido = 0f;
                ruido += Mathf.PerlinNoise(x * 0.01f, y * 0.01f) * 0.6f;
                ruido += Mathf.PerlinNoise(x * 0.04f, y * 0.04f) * 0.3f;
                ruido += Mathf.PerlinNoise(x * 0.1f, y * 0.1f) * 0.1f;

                alturas[y, x] = falloff * Mathf.Clamp01(ruido * 0.8f + 0.25f);
            }
        }
        data.SetHeights(0, 0, alturas);

        // Splatmap: marron/tierra en zonas bajas-medias, dorado/ichu en zonas altas
        TerrainLayer capaTierra = new TerrainLayer();
        capaTierra.diffuseTexture = CrearTexturaRuido(new Color(0.54f, 0.42f, 0.30f), new Color(0.45f, 0.35f, 0.24f));
        capaTierra.tileSize = new Vector2(45f, 45f);

        TerrainLayer capaDorado = new TerrainLayer();
        capaDorado.diffuseTexture = CrearTexturaRuido(new Color(0.77f, 0.64f, 0.30f), new Color(0.68f, 0.55f, 0.24f));
        capaDorado.tileSize = new Vector2(35f, 35f);

        data.terrainLayers = new TerrainLayer[] { capaTierra, capaDorado };

        int resAlpha = data.alphamapResolution;
        float[,,] alphamaps = new float[resAlpha, resAlpha, 2];
        for (int y = 0; y < resAlpha; y++)
        {
            for (int x = 0; x < resAlpha; x++)
            {
                float alturaNormalizada = data.GetInterpolatedHeight(x / (float)resAlpha, y / (float)resAlpha) / alturaMax;
                float pesoDorado = Mathf.Clamp01((alturaNormalizada - 0.15f) / 0.5f);
                alphamaps[y, x, 0] = 1f - pesoDorado; // tierra
                alphamaps[y, x, 1] = pesoDorado;      // dorado/ichu
            }
        }
        data.SetAlphamaps(0, 0, alphamaps);

        GameObject terrenoGO = Terrain.CreateTerrainGameObject(data);
        terrenoGO.name = "Terreno_Cerros_Altiplano";
        terrenoGO.transform.position = new Vector3(-tamano / 2f, -18f, -tamano / 2f);
        if (padre != null) terrenoGO.transform.SetParent(padre);
    }

    static Texture2D CrearTexturaRuido(Color colorA, Color colorB)
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
                tex.SetPixel(x, y, Color.Lerp(colorA, colorB, n));
            }
        }
        tex.Apply();
        return tex;
    }

    // ============================================================
    // 2. PARCHES DE TOTORA (juncos verdes/dorados en la orilla poco profunda)
    // ============================================================
    static void CrearTotoraInterno(Transform padre)
    {
        Material matTotora = CrearMaterial("M_Totora", new Color(0.62f, 0.62f, 0.28f), 0f, 0.2f);

        GameObject raizTotora = new GameObject("Parches_Totora");
        if (padre != null) raizTotora.transform.SetParent(padre);

        float radioInterno = 190f;  // borde del agua profunda
        float radioExterno = 260f;  // hacia la orilla
        int numParches = 36;

        System.Random rnd = new System.Random(1234);

        for (int p = 0; p < numParches; p++)
        {
            float angulo = (float)(rnd.NextDouble() * Mathf.PI * 2);
            float radio = radioInterno + (float)rnd.NextDouble() * (radioExterno - radioInterno);
            Vector3 centroParche = new Vector3(Mathf.Cos(angulo) * radio, 0f, Mathf.Sin(angulo) * radio);

            GameObject parche = new GameObject("Parche_Totora_" + p);
            parche.transform.SetParent(raizTotora.transform);
            parche.transform.position = centroParche;

            int numJuncos = 6 + rnd.Next(0, 8);
            for (int j = 0; j < numJuncos; j++)
            {
                float offX = ((float)rnd.NextDouble() - 0.5f) * 3.5f;
                float offZ = ((float)rnd.NextDouble() - 0.5f) * 3.5f;
                float altura = 1.0f + (float)rnd.NextDouble() * 0.9f;

                GameObject junco = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                junco.name = "Junco";
                junco.transform.SetParent(parche.transform);
                junco.transform.localPosition = new Vector3(offX, altura / 2f - 0.15f, offZ);
                junco.transform.localRotation = Quaternion.Euler(
                    ((float)rnd.NextDouble() - 0.5f) * 6f, 0f, ((float)rnd.NextDouble() - 0.5f) * 6f);
                junco.transform.localScale = new Vector3(0.035f, altura / 2f, 0.035f);
                junco.GetComponent<MeshRenderer>().sharedMaterial = matTotora;
                Object.DestroyImmediate(junco.GetComponent<Collider>());
            }
        }
    }

    // ============================================================
    // 3. SILUETA LEJANA (balsa de totora o lancha, solo para dar escala)
    // ============================================================
    static void CrearSiluetaInterno(Transform padre)
    {
        Material matSilueta = CrearMaterialUnlit(new Color(0.05f, 0.06f, 0.09f, 1f));

        GameObject raizSilueta = new GameObject("Silueta_Lejana_Balsa");
        if (padre != null) raizSilueta.transform.SetParent(padre);
        raizSilueta.transform.position = new Vector3(320f, 0.3f, -140f);

        // Cuerpo de la balsa: dos cascos afinados (referencia de una balsa de totora tradicional)
        for (int lado = -1; lado <= 1; lado += 2)
        {
            GameObject casco = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            casco.name = "Silueta_Casco";
            casco.transform.SetParent(raizSilueta.transform);
            casco.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            casco.transform.localPosition = new Vector3(lado * 0.4f, 0f, 0f);
            casco.transform.localScale = new Vector3(0.18f, 1.4f, 0.18f);
            casco.GetComponent<MeshRenderer>().sharedMaterial = matSilueta;
            Object.DestroyImmediate(casco.GetComponent<Collider>());
        }

        // Proa curva caracteristica de la balsa (esfera pequeña elevada al frente)
        GameObject proaCurva = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        proaCurva.name = "Silueta_ProaCurva";
        proaCurva.transform.SetParent(raizSilueta.transform);
        proaCurva.transform.localPosition = new Vector3(0f, 0.5f, 1.5f);
        proaCurva.transform.localScale = new Vector3(0.3f, 0.5f, 0.3f);
        proaCurva.GetComponent<MeshRenderer>().sharedMaterial = matSilueta;
        Object.DestroyImmediate(proaCurva.GetComponent<Collider>());

        // Escala general reducida por la distancia
        raizSilueta.transform.localScale = Vector3.one * 2.2f;
    }

    // ============================================================
    // HELPERS DE MATERIAL
    // ============================================================
    static Material CrearMaterial(string nombre, Color color, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material mat = new Material(shader);
        mat.name = nombre;
        mat.color = color;
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        return mat;
    }

    static Material CrearMaterialUnlit(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        Material mat = new Material(shader);
        mat.name = "M_Silueta_Unlit";
        mat.color = color;
        return mat;
    }
}
#endif