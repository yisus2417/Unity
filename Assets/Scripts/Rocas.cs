#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

public class GeneradorRocas
{
    [MenuItem("GameObject/3D Object/Entorno Altiplano/Rocas", false, 14)]
    static void CrearRocasMenu() => CrearRocasInterno(null);

    // NUEVO: selecciona "Punto A" y "Punto B" juntos en la Hierarchy (Ctrl+Click) y corre este menu
    [MenuItem("GameObject/3D Object/Entorno Altiplano/Rocas Entre Dos Puntos (selecciona A y B)", false, 15)]
    static void CrearRocasEntrePuntosMenu()
    {
        GameObject[] sel = Selection.gameObjects;
        if (sel.Length != 2)
        {
            Debug.LogError("Selecciona exactamente 2 objetos en la Hierarchy (tu 'Punto A' y 'Punto B') antes de usar este menu.");
            return;
        }
        CrearRocasEntrePuntos(sel[0].transform, sel[1].transform, null);
    }

    // ============================================================
    // ROCAS EN ANILLOS ALREDEDOR DE LA ORILLA (el generador original)
    // ============================================================
    public static void CrearRocasInterno(Transform padreExterno)
    {
        GameObject raizRocas = new GameObject("Rocas");
        if (padreExterno != null) raizRocas.transform.SetParent(padreExterno);

        float radioInicio = 255f;
        float radioFin = 620f;
        float espacioAngular = 9f;
        float espacioRadial = 40f;

        System.Random rnd = new System.Random(777);
        int contador = 0;

        for (float radio = radioInicio; radio <= radioFin; radio += espacioRadial)
        {
            float pasoAngular = espacioAngular * (radioInicio / radio);

            for (float angGrados = 0f; angGrados < 360f; angGrados += pasoAngular)
            {
                if (rnd.NextDouble() < 0.35) continue;

                float angulo = angGrados * Mathf.Deg2Rad;
                float jitterRadio = ((float)rnd.NextDouble() - 0.5f) * espacioRadial * 0.8f;
                float jitterAngulo = ((float)rnd.NextDouble() - 0.5f) * pasoAngular * 0.8f * Mathf.Deg2Rad;

                float r = radio + jitterRadio;
                float a = angulo + jitterAngulo;
                Vector3 posicion = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);

                CrearUnaRoca(raizRocas.transform, posicion, rnd, contador, false);
                contador++;
            }
        }

        Debug.Log($"Rocas generadas: {contador}");
    }

    // ============================================================
    // NUEVO: ROCAS GRANDES A LO LARGO DE LA RUTA A -> B
    // ============================================================
    public static void CrearRocasEntrePuntos(Transform a, Transform b, Transform padreExterno)
    {
        GameObject raiz = new GameObject("Rocas_RutaAB");
        if (padreExterno != null) raiz.transform.SetParent(padreExterno);

        System.Random rnd = new System.Random(555);

        Vector3 delta = b.position - a.position;
        float distanciaTotal = delta.magnitude;
        Vector3 direccion = delta.normalized;
        Vector3 lateral = Vector3.Cross(Vector3.up, direccion).normalized;

        float espaciado = 25f;
        int numTramos = Mathf.Max(1, Mathf.FloorToInt(distanciaTotal / espaciado));
        int contador = 0;

        for (int i = 0; i <= numTramos; i++)
        {
            float t = (float)i / numTramos;
            Vector3 puntoBase = Vector3.Lerp(a.position, b.position, t);

            int rocasEnEsteTramo = rnd.NextDouble() < 0.4 ? 2 : 1;
            for (int r = 0; r < rocasEnEsteTramo; r++)
            {
                float lado = rnd.NextDouble() < 0.5 ? -1f : 1f;
                float offsetLateral = lado * Mathf.Lerp(8f, 45f, (float)rnd.NextDouble());
                Vector3 posicion = puntoBase + lateral * offsetLateral;

                CrearUnaRoca(raiz.transform, posicion, rnd, contador, true);
                contador++;

                // 40% de probabilidad de que esta roca grande tenga 1-3 rocas chicas satelite alrededor
                // (asi se ve como una agrupacion natural, no rocas sueltas identicas y separadas)
                if (rnd.NextDouble() < 0.4)
                {
                    int numSatelites = rnd.Next(1, 4);
                    for (int s = 0; s < numSatelites; s++)
                    {
                        float anguloSat = (float)(rnd.NextDouble() * Mathf.PI * 2);
                        float distSat = Mathf.Lerp(1.5f, 4f, (float)rnd.NextDouble());
                        Vector3 posSatelite = posicion + new Vector3(Mathf.Cos(anguloSat) * distSat, 0, Mathf.Sin(anguloSat) * distSat);
                        CrearUnaRoca(raiz.transform, posSatelite, rnd, contador, false);
                        contador++;
                    }
                }
            }
        }

        Debug.Log($"Rocas colocadas a lo largo de la ruta A->B: {contador} (distancia total {distanciaTotal:F0}m).");
    }

    // ============================================================
    // UNA ROCA: esfera deformada con ruido + material de piedra variado
    // ============================================================
    static void CrearUnaRoca(Transform padre, Vector3 posicion, System.Random rnd, int indice, bool forzarGrande)
    {
        float radioBase;
        if (forzarGrande)
        {
            // TAMAÑO CUADRUPLICADO: Antes era de 1.8f a 5.0f, ahora es de 7.2f a 20.0f
            radioBase = Mathf.Lerp(7.2f, 20.0f, (float)rnd.NextDouble());
        }
        else
        {
            float categoria = (float)rnd.NextDouble();
            radioBase = categoria < 0.65f
                ? Mathf.Lerp(0.25f, 0.9f, (float)rnd.NextDouble()) // Rocas chicas (se mantienen igual)
                // TAMAÑO CUADRUPLICADO: Antes era de 1.0f a 2.8f, ahora es de 4.0f a 11.2f
                : Mathf.Lerp(4.0f, 11.2f, (float)rnd.NextDouble());
        }

        Vector3 escalaElongacion = new Vector3(
            Mathf.Lerp(0.75f, 1.3f, (float)rnd.NextDouble()),
            Mathf.Lerp(0.55f, 1.0f, (float)rnd.NextDouble()),
            Mathf.Lerp(0.75f, 1.3f, (float)rnd.NextDouble())
        );

        float semillaRuido = (float)rnd.NextDouble() * 1000f;
        Mesh meshRoca = GenerarMeshRoca(radioBase, semillaRuido, rnd);

        GameObject roca = new GameObject("Roca_" + indice);
        roca.transform.SetParent(padre);
        roca.transform.position = new Vector3(posicion.x, 0f, posicion.z);
        roca.transform.rotation = Quaternion.Euler(
            (float)rnd.NextDouble() * 15f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 15f);
        roca.transform.localScale = escalaElongacion;

        MeshFilter mf = roca.AddComponent<MeshFilter>();
        mf.sharedMesh = meshRoca;

        MeshRenderer mr = roca.AddComponent<MeshRenderer>();
        Color colorBase = ColorPiedraAleatorio(rnd);
        Material matSeco = CrearMaterialPiedra(colorBase, rnd, false);
        Material matHumedo = CrearMaterialPiedra(colorBase, rnd, true);
        mr.sharedMaterials = new Material[] { matSeco, matHumedo };

        MeshCollider mc = roca.AddComponent<MeshCollider>();
        mc.sharedMesh = meshRoca;
        mc.convex = false;

        roca.layer = 9; // layer numerico para deteccion de MoverEntrePuntos (no necesita nombre asignado)
    }

    static Mesh GenerarMeshRoca(float radio, float semilla, System.Random rnd)
    {
        int subdivisiones = 3; // mas detalle que antes (mas facetas de fractura visibles de cerca)
        List<Vector3> verts = new List<Vector3>();
        List<int> tris = new List<int>();
        ConstruirIcosaedro(verts, tris);
        for (int s = 0; s < subdivisiones; s++) Subdividir(verts, tris);

        int numFacetas = rnd.Next(4, 8); // mas caras de fractura = look mas rocoso/anguloso
        List<Vector3> normalesFaceta = new List<Vector3>();
        List<float> profundidadFaceta = new List<float>();
        for (int f = 0; f < numFacetas; f++)
        {
            normalesFaceta.Add(new Vector3(
                (float)rnd.NextDouble() * 2f - 1f,
                (float)rnd.NextDouble() * 2f - 1f,
                (float)rnd.NextDouble() * 2f - 1f).normalized);
            profundidadFaceta.Add(Mathf.Lerp(0.75f, 0.92f, (float)rnd.NextDouble()));
        }

        for (int i = 0; i < verts.Count; i++)
        {
            Vector3 dir = verts[i].normalized;

            float ruido = 0f;
            ruido += Mathf.PerlinNoise(dir.x * 2.2f + semilla, dir.y * 2.2f + semilla) * 0.5f;
            ruido += Mathf.PerlinNoise(dir.y * 4.5f + semilla, dir.z * 4.5f + semilla) * 0.3f;
            ruido += Mathf.PerlinNoise(dir.z * 8.0f + semilla, dir.x * 8.0f + semilla) * 0.2f;

            float factor = 0.72f + ruido * 0.55f;

            foreach (var idxFac in System.Linq.Enumerable.Range(0, normalesFaceta.Count))
            {
                float proyeccion = Vector3.Dot(dir, normalesFaceta[idxFac]);
                if (proyeccion > 0.55f)
                {
                    float t = Mathf.InverseLerp(0.55f, 1f, proyeccion);
                    factor = Mathf.Lerp(factor, profundidadFaceta[idxFac], t);
                }
            }

            verts[i] = dir * radio * factor;
        }

        // Separa triangulos en 2 submeshes segun altura local: base humeda/oscura vs parte seca arriba
        float umbralHumedo = -radio * 0.12f;
        List<int> trisSecos = new List<int>();
        List<int> trisHumedos = new List<int>();
        for (int i = 0; i < tris.Count; i += 3)
        {
            float yPromedio = (verts[tris[i]].y + verts[tris[i + 1]].y + verts[tris[i + 2]].y) / 3f;
            List<int> destino = (yPromedio < umbralHumedo) ? trisHumedos : trisSecos;
            destino.Add(tris[i]); destino.Add(tris[i + 1]); destino.Add(tris[i + 2]);
        }
        // si por tamano/forma un submesh queda vacio, Unity se queja -- garantiza al menos 1 triangulo en cada uno
        if (trisHumedos.Count == 0) { trisHumedos.AddRange(trisSecos.GetRange(0, 3)); }
        if (trisSecos.Count == 0) { trisSecos.AddRange(trisHumedos.GetRange(0, 3)); }

        Mesh mesh = new Mesh();
        mesh.name = "Mesh_Roca";
        mesh.SetVertices(verts);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(trisSecos, 0);
        mesh.SetTriangles(trisHumedos, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void ConstruirIcosaedro(List<Vector3> verts, List<int> tris)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] v = new Vector3[]
        {
            new Vector3(-1,  t,  0), new Vector3( 1,  t,  0), new Vector3(-1, -t,  0), new Vector3( 1, -t,  0),
            new Vector3( 0, -1,  t), new Vector3( 0,  1,  t), new Vector3( 0, -1, -t), new Vector3( 0,  1, -t),
            new Vector3( t,  0, -1), new Vector3( t,  0,  1), new Vector3(-t,  0, -1), new Vector3(-t,  0,  1)
        };
        for (int i = 0; i < v.Length; i++) verts.Add(v[i].normalized * 0.5f);

        int[] triIdx = new int[]
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
            1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
            4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };
        tris.AddRange(triIdx);
    }

    static void Subdividir(List<Vector3> verts, List<int> tris)
    {
        Dictionary<long, int> cachePuntoMedio = new Dictionary<long, int>();
        List<int> nuevosTris = new List<int>();

        int PuntoMedio(int i1, int i2)
        {
            long clave = ((long)Mathf.Min(i1, i2) << 32) + Mathf.Max(i1, i2);
            if (cachePuntoMedio.TryGetValue(clave, out int existente)) return existente;

            Vector3 punto = ((verts[i1] + verts[i2]) * 0.5f).normalized * verts[i1].magnitude;
            verts.Add(punto);
            int nuevoIndice = verts.Count - 1;
            cachePuntoMedio[clave] = nuevoIndice;
            return nuevoIndice;
        }

        for (int i = 0; i < tris.Count; i += 3)
        {
            int a = tris[i], b = tris[i + 1], c = tris[i + 2];
            int ab = PuntoMedio(a, b);
            int bc = PuntoMedio(b, c);
            int ca = PuntoMedio(c, a);

            nuevosTris.AddRange(new int[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        tris.Clear();
        tris.AddRange(nuevosTris);
    }

    static Color ColorPiedraAleatorio(System.Random rnd)
    {
        Color[] paleta = new Color[]
        {
            new Color(0.42f, 0.41f, 0.40f),
            new Color(0.50f, 0.46f, 0.40f),
            new Color(0.35f, 0.33f, 0.31f),
            new Color(0.47f, 0.40f, 0.33f),
            new Color(0.40f, 0.42f, 0.38f),
        };
        Color baseColor = paleta[rnd.Next(paleta.Length)];
        float variacion = 0.05f;
        return new Color(
            Mathf.Clamp01(baseColor.r + ((float)rnd.NextDouble() - 0.5f) * variacion),
            Mathf.Clamp01(baseColor.g + ((float)rnd.NextDouble() - 0.5f) * variacion),
            Mathf.Clamp01(baseColor.b + ((float)rnd.NextDouble() - 0.5f) * variacion)
        );
    }

    static Material CrearMaterialPiedra(Color colorBase, System.Random rnd, bool humedo)
    {
        Color colorFinal = humedo
            ? colorBase * 0.55f  // base mas oscura, como piedra mojada por el oleaje
            : colorBase;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material mat = new Material(shader);
        mat.name = (humedo ? "M_Roca_Humeda_" : "M_Roca_Seca_") + ColorUtility.ToHtmlStringRGB(colorFinal);
        mat.color = colorFinal;
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        // la parte humeda es bastante mas brillante (agua sobre la piedra), la seca es mate
        float smoothness = humedo ? Mathf.Lerp(0.45f, 0.65f, (float)rnd.NextDouble()) : Mathf.Lerp(0.05f, 0.2f, (float)rnd.NextDouble());
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        return mat;
    }
}
#endif