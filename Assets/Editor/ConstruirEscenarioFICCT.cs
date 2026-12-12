#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Construye automáticamente el escenario completo del Módulo 236 de la FICCT (UAGRM):
// bloque rectangular de 4 pisos (66 x 24 m) con azotea plana, pasillo interior cerrado, escaleras
// norte y sur, baños al fondo (sur) de cada piso, laboratorios de cómputo en el Piso 3, auditorio,
// patio/cancha como punto de encuentro, NPC, misiones, fuego, humo, señales, luces y HUD.
// Menú: FICCT > Construir Escenario Completo.
// Consola: Unity -batchmode -quit -projectPath . -executeMethod ConstruirEscenarioFICCT.ConstruirYGuardarBatch
public static class ConstruirEscenarioFICCT
{
    const string RutaEscena = "Assets/Scenes/Escenario.unity";
    const string RutaNavMesh = "Assets/Scenes/Escenario/NavMesh-Navegacion.asset";
    const string CarpetaMateriales = "Assets/Materiales/Generados";
    const float AlturaPiso = 3.3f;
    const float BaseY = 0.05f;      // el piso de planta baja queda 5 cm sobre el patio
    const float Muro = 0.2f;
    const float AltoMuro = 3.1f;    // de piso a losa
    const float AnchoPuerta = 1.6f;
    const float Ancho = 24f, Largo = 66f;
    // Bandas: aulas oeste X 0-10, pasillo X 10-14, aulas este X 14-24.

    static readonly string[] NombrePiso = { "Planta Baja", "Piso 1", "Piso 2", "Piso 3" };
    static Dictionary<string, Material> mats;
    static Transform raiz;
    static List<Light> lucesNormales, lucesEmergencia, lucesAlarma;
    static List<Renderer> lamparas;
    static List<SenalSalida> senales;
    static List<SenalSalida> senalesSur;
    static Material matSenal;

    static float Y(int piso) => BaseY + piso * AlturaPiso;

    [MenuItem("FICCT/Construir Escenario Completo")]
    public static void ConstruirDesdeMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Construir();
        EditorUtility.DisplayDialog("FICCT", "Escenario construido y guardado en " + RutaEscena, "OK");
    }

    public static void ConstruirYGuardarBatch()
    {
        Construir();
        Debug.Log("[FICCT] Escenario construido en modo batch.");
    }

    static void Construir()
    {
        var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        mats = new Dictionary<string, Material>();
        lucesNormales = new List<Light>(); lucesEmergencia = new List<Light>(); lucesAlarma = new List<Light>();
        lamparas = new List<Renderer>(); senales = new List<SenalSalida>(); senalesSur = new List<SenalSalida>();
        CrearMateriales();
        matSenal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/M_SenalSalida.mat");

        raiz = new GameObject("Modulo236_FICCT").transform;
        Ambiente();
        Exterior();
        for (int p = 0; p < 4; p++) ConstruirPiso(p);
        Escalera(true);
        Escalera(false);
        Techo();

        // 1) Hornear NavMesh solo con la geometría fija.
        NavMeshSurface superficie = HornearNavMesh();

        // 2) Lo dinámico (no forma parte del NavMesh).
        var gestorGO = new GameObject("GestorSimulacro");
        var gestor = gestorGO.AddComponent<GestorSimulacro>();
        var humoAmbiente = gestorGO.AddComponent<HumoAmbiente>();
        Set(humoAmbiente, "densidadMaxima", 0.025f);
        Set(humoAmbiente, "segundosHastaMaximo", 120f);
        AgregarEventoPersistente(gestor, "alIniciarEmergencia", humoAmbiente, nameof(HumoAmbiente.Activar));

        Transform puntoEncuentro = PatioYZonaSegura();
        Transform salidaNorte = Punto("Salida_Norte_Principal", new Vector3(12f, 0f, 69f));
        Transform salidaSur = Punto("Salida_Sur_Emergencia", new Vector3(16.5f, 0f, -3f));
        Transform salidaEste = Punto("Salida_Este_Patio", new Vector3(27f, 0f, 51f));
        Transform[] salidas = { salidaNorte, salidaSur, salidaEste };

        GameObject jugador = CrearJugador(new Vector3(12f, Y(1) + 0.05f, 48f), out Camera camara);
        var bloqueo = CrearBloqueo(salidaSur);
        CrearIncendio();
        CrearMisiones(jugador);
        CrearNPCs(puntoEncuentro, salidas);
        CrearAtrapados(puntoEncuentro);
        CrearIluminacionEmergencia();
        CrearHUD(jugador);

        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena, RutaEscena);
        var lista = EditorBuildSettings.scenes.Where(s => s.path != RutaEscena).ToList();
        lista.Insert(0, new EditorBuildSettingsScene(RutaEscena, true));
        EditorBuildSettings.scenes = lista.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("[FICCT] Escenario listo: " + RutaEscena);
    }

    // ------------------------------------------------------------------ materiales
    static void CrearMateriales()
    {
        if (!AssetDatabase.IsValidFolder(CarpetaMateriales)) AssetDatabase.CreateFolder("Assets/Materiales", "Generados");
        AssetDatabase.DeleteAsset(CarpetaMateriales + "/M_Teja.mat");   // el Módulo 236 no tiene techo de teja
        Mat("ParedBlanca", new Color(0.95f, 0.95f, 0.93f));
        Mat("PisoCeramica", new Color(0.80f, 0.80f, 0.78f), 0.6f);
        Mat("PisoPasillo", new Color(0.86f, 0.86f, 0.84f), 0.65f);
        Mat("Techo", new Color(0.97f, 0.97f, 0.97f));
        Mat("Madera", new Color(0.26f, 0.15f, 0.08f), 0.35f);
        Mat("Vidrio", new Color(0.08f, 0.1f, 0.13f), 0.95f);
        Mat("Metal", new Color(0.55f, 0.56f, 0.58f), 0.7f);
        Mat("AsientoAzul", new Color(0.12f, 0.28f, 0.7f));
        Mat("Cesped", new Color(0.2f, 0.55f, 0.22f));
        Mat("Linea", new Color(0.95f, 0.95f, 0.95f));
        Mat("Concreto", new Color(0.58f, 0.57f, 0.55f));
        Mat("Escombros", new Color(0.35f, 0.3f, 0.27f));
        Mat("Pizarra", new Color(0.1f, 0.3f, 0.2f));
        Mat("Monitor", new Color(0.03f, 0.03f, 0.04f), 0.8f);
        Mat("Rojo", new Color(0.85f, 0.08f, 0.08f));
        Mat("Naranja", new Color(1f, 0.5f, 0.05f));
        Mat("Piel", new Color(0.8f, 0.62f, 0.48f));
        Mat("Ayuda", new Color(1f, 0.85f, 0.1f), 0f, new Color(1f, 0.7f, 0f) * 2f);
        Mat("Lampara", Color.white, 0f, Color.white * 1.5f);
        Mat("LamparaApagada", new Color(0.5f, 0.5f, 0.5f));
        Mat("Barandal", new Color(0.25f, 0.25f, 0.28f), 0.5f);
        // Fachada rectangular y azotea plana.
        Mat("Fachada", new Color(0.83f, 0.84f, 0.85f));
        Mat("LosaAzotea", new Color(0.62f, 0.62f, 0.60f));
        Mat("Aluminio", new Color(0.78f, 0.79f, 0.81f), 0.8f);
        // Pasillos reales de la FICCT.
        Mat("Zocalo", new Color(0.22f, 0.22f, 0.24f));
        Mat("TuberiaRoja", new Color(0.75f, 0.05f, 0.05f), 0.6f);
        Mat("PlacaAzul", new Color(0.05f, 0.22f, 0.6f), 0.4f);
        Mat("MuralAzul", new Color(0.12f, 0.3f, 0.62f));
        // Aulas, laboratorios y baños.
        Mat("Cortina", new Color(0.06f, 0.1f, 0.3f));
        Mat("AireAC", new Color(0.97f, 0.97f, 0.97f), 0.5f);
        Mat("PizarraBlanca", new Color(0.98f, 0.98f, 0.98f), 0.85f);
        Mat("Rack", new Color(0.08f, 0.08f, 0.09f), 0.5f);
        Mat("TorrePC", new Color(0.12f, 0.12f, 0.13f), 0.4f);
        Mat("Silla", new Color(0.1f, 0.1f, 0.12f));
        Mat("AzulejoBlanco", new Color(0.97f, 0.97f, 0.97f), 0.9f);
        Mat("PisoBano", new Color(0.15f, 0.15f, 0.16f), 0.7f);
        Mat("Granito", new Color(0.45f, 0.45f, 0.46f), 0.8f);
        Mat("Espejo", new Color(0.75f, 0.8f, 0.85f), 0.98f);
        Mat("Cubiculo", new Color(0.78f, 0.79f, 0.8f), 0.5f);
        Mat("Inodoro", Color.white, 0.9f);
        // Escaleras de terrazo.
        Mat("Terrazo", new Color(0.55f, 0.55f, 0.54f), 0.55f);
        Mat("Nariz", new Color(0.35f, 0.35f, 0.36f), 0.4f);
        Color[] camisas = { new Color(0.2f, 0.4f, 0.8f), new Color(0.8f, 0.2f, 0.2f), new Color(0.2f, 0.6f, 0.3f), new Color(0.9f, 0.8f, 0.2f), new Color(0.5f, 0.3f, 0.7f), new Color(0.15f, 0.15f, 0.15f) };
        for (int i = 0; i < camisas.Length; i++) Mat("Camisa" + i, camisas[i]);
    }

    static Material Mat(string nombre, Color color, float suavidad = 0.2f, Color? emision = null)
    {
        string ruta = CarpetaMateriales + "/M_" + nombre + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        bool nuevo = m == null;
        if (nuevo)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            m = new Material(s);
        }
        m.SetColor("_BaseColor", color);
        m.color = color;
        m.SetFloat("_Smoothness", suavidad);
        if (emision.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emision.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        if (nuevo) AssetDatabase.CreateAsset(m, ruta); else EditorUtility.SetDirty(m);
        mats[nombre] = m;
        return m;
    }

    // ------------------------------------------------------------------ utilidades
    static GameObject Caja(string nombre, Vector3 min, Vector3 max, string mat, Transform padre = null, bool colision = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nombre;
        go.transform.SetParent(padre != null ? padre : raiz, false);
        go.transform.position = (min + max) / 2f;
        go.transform.localScale = new Vector3(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y), Mathf.Abs(max.z - min.z));
        go.GetComponent<Renderer>().sharedMaterial = mats[mat];
        if (!colision) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject CajaCentro(string nombre, Vector3 centro, Vector3 tam, string mat, Transform padre = null, bool colision = true)
    {
        return Caja(nombre, centro - tam / 2f, centro + tam / 2f, mat, padre, colision);
    }

    static Transform Grupo(string nombre, Transform padre = null)
    {
        var t = new GameObject(nombre).transform;
        t.SetParent(padre != null ? padre : raiz, false);
        return t;
    }

    static Transform Punto(string nombre, Vector3 pos, Transform padre = null)
    {
        var t = new GameObject(nombre).transform;
        t.SetParent(padre, false);
        t.position = pos;
        return t;
    }

    // Muro a lo largo de Z (x fijo) o de X (z fijo) con huecos de puerta [inicio, fin].
    static void MuroZ(Transform g, float x, float z0, float z1, float y, string mat, params Vector2[] huecos)
    {
        float cursor = z0;
        foreach (Vector2 h in huecos.OrderBy(h => h.x))
        {
            if (h.x > cursor) Caja("Muro", new Vector3(x - Muro / 2, y, cursor), new Vector3(x + Muro / 2, y + AltoMuro, h.x), mat, g);
            Caja("Dintel", new Vector3(x - Muro / 2, y + 2.3f, h.x), new Vector3(x + Muro / 2, y + AltoMuro, h.y), mat, g);
            cursor = h.y;
        }
        if (z1 > cursor) Caja("Muro", new Vector3(x - Muro / 2, y, cursor), new Vector3(x + Muro / 2, y + AltoMuro, z1), mat, g);
    }

    static void MuroX(Transform g, float z, float x0, float x1, float y, string mat, params Vector2[] huecos)
    {
        float cursor = x0;
        foreach (Vector2 h in huecos.OrderBy(h => h.x))
        {
            if (h.x > cursor) Caja("Muro", new Vector3(cursor, y, z - Muro / 2), new Vector3(h.x, y + AltoMuro, z + Muro / 2), mat, g);
            Caja("Dintel", new Vector3(h.x, y + 2.3f, z - Muro / 2), new Vector3(h.y, y + AltoMuro, z + Muro / 2), mat, g);
            cursor = h.y;
        }
        if (x1 > cursor) Caja("Muro", new Vector3(cursor, y, z - Muro / 2), new Vector3(x1, y + AltoMuro, z + Muro / 2), mat, g);
    }

    static Vector2 Hueco(float centro, float ancho = AnchoPuerta) => new Vector2(centro - ancho / 2f, centro + ancho / 2f);

    // Tramos macizos de [a, b] que quedan entre los huecos (con margen).
    static List<Vector2> Segmentos(float a, float b, IEnumerable<Vector2> huecos, float margen)
    {
        var res = new List<Vector2>();
        float cur = a;
        foreach (Vector2 h in huecos.OrderBy(h => h.x))
        {
            if (h.x - margen > cur) res.Add(new Vector2(cur, Mathf.Min(b, h.x - margen)));
            cur = Mathf.Max(cur, h.y + margen);
        }
        if (b > cur) res.Add(new Vector2(cur, b));
        return res;
    }

    // Cilindro sin colisión entre dos puntos (tuberías, pasamanos).
    static GameObject Tubo(string nombre, Vector3 a, Vector3 b, float diametro, string mat, Transform padre)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.position = (a + b) / 2f;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
        go.transform.localScale = new Vector3(diametro, (b - a).magnitude / 2f, diametro);
        go.GetComponent<Renderer>().sharedMaterial = mats[mat];
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // Asigna campos privados [SerializeField] por nombre.
    static SerializedProperty Prop(Object o, string campo, out SerializedObject so)
    {
        so = new SerializedObject(o);
        var p = so.FindProperty(campo);
        if (p == null) throw new System.Exception("[FICCT] Campo '" + campo + "' no existe en " + o.GetType().Name);
        return p;
    }
    static void Set(Object o, string c, float v) { var p = Prop(o, c, out var so); p.floatValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
    static void Set(Object o, string c, int v) { var p = Prop(o, c, out var so); p.intValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
    static void Set(Object o, string c, bool v) { var p = Prop(o, c, out var so); p.boolValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
    static void Set(Object o, string c, string v) { var p = Prop(o, c, out var so); p.stringValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
    static void Set(Object o, string c, Object v) { var p = Prop(o, c, out var so); p.objectReferenceValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
    static void Set(Object o, string c, Bounds v) { var p = Prop(o, c, out var so); p.boundsValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
    static void SetArray<T>(Object o, string c, IList<T> valores) where T : Object
    {
        var p = Prop(o, c, out var so);
        p.arraySize = valores.Count;
        for (int i = 0; i < valores.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = valores[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void AgregarEventoPersistente(Object duenio, string campo, Object destino, string metodo)
    {
        var p = Prop(duenio, campo, out var so);
        var llamadas = p.FindPropertyRelative("m_PersistentCalls.m_Calls");
        int i = llamadas.arraySize;
        llamadas.arraySize = i + 1;
        var l = llamadas.GetArrayElementAtIndex(i);
        l.FindPropertyRelative("m_Target").objectReferenceValue = destino;
        l.FindPropertyRelative("m_MethodName").stringValue = metodo;
        l.FindPropertyRelative("m_Mode").intValue = 1;          // sin argumentos
        l.FindPropertyRelative("m_CallState").intValue = 2;     // RuntimeOnly
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static Light Luz(string nombre, Vector3 pos, Color color, float intensidad, float rango, Transform padre)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensidad;
        l.range = rango;
        l.shadows = LightShadows.None;
        return l;
    }

    static TextMeshPro Texto3D(string texto, Vector3 pos, Quaternion rot, float tam, Color color, Transform padre)
    {
        var go = new GameObject("Texto_" + texto);
        go.transform.SetParent(padre, false);
        go.transform.position = pos;
        go.transform.rotation = rot;
        var t = go.AddComponent<TextMeshPro>();
        t.text = texto;
        t.fontSize = tam;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(4f, 1f);
        return t;
    }

    // ------------------------------------------------------------------ ambiente y exterior
    static void Ambiente()
    {
        var sol = new GameObject("Sol").AddComponent<Light>();
        sol.type = LightType.Directional;
        sol.intensity = 1.2f;
        sol.color = new Color(1f, 0.96f, 0.88f);
        sol.shadows = LightShadows.Soft;
        sol.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        sol.gameObject.name = "Sol";
        RenderSettings.sun = sol;
        RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.fog = false;

        var perfil = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
        if (perfil != null)
        {
            var vol = new GameObject("Global Volume").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = perfil;
        }
    }

    static void Exterior()
    {
        Transform g = Grupo("Exterior");
        Caja("Suelo_Campus", new Vector3(-25f, -0.5f, -25f), new Vector3(85f, 0f, 95f), "Concreto", g);
        // Muros invisibles: límites del mapa.
        float alto = 12f;
        foreach (var (min, max) in new[] {
            (new Vector3(-26f, 0f, -26f), new Vector3(-25f, alto, 96f)), (new Vector3(85f, 0f, -26f), new Vector3(86f, alto, 96f)),
            (new Vector3(-26f, 0f, -26f), new Vector3(86f, alto, -25f)), (new Vector3(-26f, 0f, 95f), new Vector3(86f, alto, 96f)) })
        {
            var l = Caja("Limite_Mapa", min, max, "Concreto", g);
            Object.DestroyImmediate(l.GetComponent<MeshRenderer>());
        }
        // Calle interna y parqueo al norte, jardines al oeste.
        Caja("Calle_Norte", new Vector3(-25f, 0f, 72f), new Vector3(85f, 0.01f, 80f), "Escombros", g, false);
        Caja("Jardin_Oeste", new Vector3(-20f, 0f, 0f), new Vector3(-3f, 0.02f, 66f), "Cesped", g, false);
    }

    static Transform PatioYZonaSegura()
    {
        Transform g = Grupo("Patio_Cancha_PuntoEncuentro");
        Caja("Cancha_Sintetica", new Vector3(30f, 0f, 14f), new Vector3(62f, 0.04f, 52f), "Cesped", g);
        Caja("Linea_Centro", new Vector3(30f, 0.04f, 32.9f), new Vector3(62f, 0.05f, 33.1f), "Linea", g, false);
        foreach (float x in new[] { 30.5f, 61.5f }) Caja("Linea_Banda", new Vector3(x - 0.1f, 0.04f, 14f), new Vector3(x + 0.1f, 0.05f, 52f), "Linea", g, false);
        foreach (float z in new[] { 14.5f, 51.5f }) Caja("Linea_Fondo", new Vector3(30f, 0.04f, z - 0.1f), new Vector3(62f, 0.05f, z + 0.1f), "Linea", g, false);
        // Caminera desde las salidas hacia el patio.
        Caja("Caminera_Este", new Vector3(24f, 0f, 46f), new Vector3(30f, 0.03f, 56f), "PisoPasillo", g, false);

        var zona = new GameObject("ZonaSegura");
        zona.transform.SetParent(g, false);
        zona.transform.position = new Vector3(46f, 2f, 33f);
        var caja = zona.AddComponent<BoxCollider>();
        caja.size = new Vector3(30f, 4f, 36f);
        caja.isTrigger = true;
        var rb = zona.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        zona.AddComponent<ZonaSegura>();
        Texto3D("PUNTO DE ENCUENTRO", new Vector3(46f, 3.5f, 52.5f), Quaternion.identity, 6f, Color.green, g);
        CajaCentro("Cartel_Poste", new Vector3(46f, 1.5f, 52.8f), new Vector3(0.15f, 3f, 0.15f), "Metal", g);
        return Punto("PuntoEncuentro", new Vector3(46f, 0.05f, 33f), g);
    }

    // ------------------------------------------------------------------ edificio
    struct Ambiente236 { public bool oeste; public float z0, z1; public string nombre; public string tipo; }

    // Distribución real: baños al fondo (extremo sur) de TODOS los pisos, aulas en PB/P1/P2
    // y laboratorios de cómputo/redes en el último piso (Piso 3).
    static List<Ambiente236> Distribucion(int piso)
    {
        var l = new List<Ambiente236>();
        void A(bool oeste, float z0, float z1, string n, string t) => l.Add(new Ambiente236 { oeste = oeste, z0 = z0, z1 = z1, nombre = n, tipo = t });
        A(true, 0, 11, "Baños " + NombrePiso[piso], "banos");
        if (piso == 0)
        {
            A(true, 11, 22, "Aula 236-01", "aula"); A(true, 22, 44, "Auditorio 236", "auditorio");
            A(true, 44, 55, "Aula 236-02", "aula"); A(true, 55, 66, "Vestíbulo", "vestibulo");
            A(false, 10, 22, "Decanatura FICCT", "oficina"); A(false, 22, 34, "Dirección de Carreras", "oficina");
            A(false, 34, 46, "Sala de Docentes", "oficina"); A(false, 46, 56, "Hall Este", "vestibulo");
        }
        else if (piso < 3)
        {
            int b = piso * 10;
            A(true, 11, 22, "Aula 236-" + (b + 1), "aula"); A(true, 22, 33, "Aula 236-" + (b + 2), "aula");
            A(true, 33, 44, "Aula 236-" + (b + 3), "aula"); A(true, 44, 55, "Aula 236-" + (b + 4), "aula");
            A(true, 55, 66, "Aula 236-" + (b + 5), "aula");
            A(false, 10, 22, "Aula 236-" + (b + 6), "aula"); A(false, 22, 34, "Aula 236-" + (b + 7), "aula");
            A(false, 34, 46, "Aula 236-" + (b + 8), "aula"); A(false, 46, 56, "Aula 236-" + (b + 9), "aula");
        }
        else
        {
            A(true, 11, 33, "Laboratorio de Cómputo 1", "lab"); A(true, 33, 55, "Laboratorio de Cómputo 2", "lab");
            A(true, 55, 66, "Laboratorio de Robótica", "lab");
            A(false, 10, 34, "Laboratorio de Redes y Telecom.", "lab"); A(false, 34, 56, "Laboratorio de Cómputo 3", "lab");
        }
        return l;
    }

    static Vector3 CentroAmbiente(int piso, string nombreContiene)
    {
        foreach (var a in Distribucion(piso))
            if (a.nombre.Contains(nombreContiene))
                return new Vector3(a.oeste ? 5f : 19f, Y(piso), (a.z0 + a.z1) / 2f);
        return new Vector3(12f, Y(piso), 33f);
    }

    static Bounds LimitesAmbiente(int piso, string nombreContiene)
    {
        foreach (var a in Distribucion(piso))
            if (a.nombre.Contains(nombreContiene))
                return new Bounds(new Vector3(a.oeste ? 5f : 19f, Y(piso) + 1.5f, (a.z0 + a.z1) / 2f), new Vector3(9.6f, 3f, a.z1 - a.z0 - 0.4f));
        return new Bounds();
    }

    static void ConstruirPiso(int p)
    {
        Transform g = Grupo(NombrePiso[p]);
        float y = Y(p);
        // Losa (con huecos para las escaleras en los pisos superiores).
        Caja("Losa_Oeste_Pasillo", new Vector3(0f, y - 0.25f, 0f), new Vector3(14f, y, Largo), p == 0 ? "PisoCeramica" : "PisoCeramica", g);
        Caja("Losa_Este", new Vector3(14f, y - 0.25f, 10f), new Vector3(Ancho, y, 56f), "PisoCeramica", g);
        Caja("Piso_Pasillo", new Vector3(10f, y, 0f), new Vector3(14f, y + 0.005f, Largo), "PisoPasillo", g, false);
        if (p == 0)
        {
            Caja("Losa_EscaleraSur", new Vector3(14f, y - 0.25f, 0f), new Vector3(Ancho, y, 10f), "PisoCeramica", g);
            Caja("Losa_EscaleraNorte", new Vector3(14f, y - 0.25f, 56f), new Vector3(Ancho, y, Largo), "PisoCeramica", g);
        }
        else
        {
            bool impar = p % 2 == 1;
            // Descanso activo de cada escalera en este piso.
            Caja("Descanso_Sur", new Vector3(14f, y - 0.25f, impar ? 8f : 0f), new Vector3(Ancho, y, impar ? 10f : 2f), "PisoCeramica", g);
            Caja("Descanso_Norte", new Vector3(14f, y - 0.25f, impar ? 56f : 64f), new Vector3(Ancho, y, impar ? 58f : 66f), "PisoCeramica", g);
        }

        // Muros exteriores.
        var huecosSur = new List<Vector2>(); var huecosNorte = new List<Vector2>(); var huecosEste = new List<Vector2>();
        if (p == 0)
        {
            huecosNorte.Add(new Vector2(10.2f, 13.8f));     // entrada principal (norte, al final del pasillo)
            huecosSur.Add(new Vector2(14.8f, 18.2f));       // salida de emergencia (escalera sur)
            huecosEste.Add(new Vector2(49f, 53f));          // salida al patio/cancha
        }
        MuroX(g, 0f, 0f, Ancho, y, "ParedBlanca", huecosSur.ToArray());
        MuroX(g, Largo, 0f, Ancho, y, "ParedBlanca", huecosNorte.ToArray());
        MuroZ(g, 0f, 0f, Largo, y, "ParedBlanca");
        MuroZ(g, Ancho, 0f, Largo, y, "ParedBlanca", huecosEste.ToArray());
        Fachada(g, p, y);

        // Aulas y ambientes.
        var oesteHuecos = new List<Vector2>(); var esteHuecos = new List<Vector2>();
        foreach (var a in Distribucion(p))
        {
            float xMuro = a.oeste ? 10f : 14f;
            bool abierto = a.tipo == "vestibulo";
            if (abierto) (a.oeste ? oesteHuecos : esteHuecos).Add(new Vector2(a.z0 + 0.3f, a.z1 - 0.3f));
            else
            {
                bool doble = a.tipo == "lab" || a.tipo == "auditorio";
                // El acceso norte del Lab. de Cómputo 1 lleva la puerta cortahumo (misión) en vez de la de madera.
                bool cortahumo = p == 3 && a.nombre.Contains("Cómputo 1");
                float zPuerta = a.z1 - 2f;
                (a.oeste ? oesteHuecos : esteHuecos).Add(Hueco(zPuerta));
                if (doble) { if (!cortahumo) PuertaDoble(g, xMuro, zPuerta, y, a.oeste); }
                else PuertaMadera(g, xMuro, zPuerta, y, a.oeste);
                PlacaPuerta(g, a, xMuro, zPuerta, y);
                if (a.tipo == "aula" || a.tipo == "lab") Mural(g, a.oeste, xMuro, zPuerta - 1.5f, y);
                if (doble)
                {
                    float z2 = a.z0 + 2f;
                    (a.oeste ? oesteHuecos : esteHuecos).Add(Hueco(z2));
                    PuertaDoble(g, xMuro, z2, y, a.oeste);
                }
            }
            // Muro divisorio al final del ambiente.
            if (a.oeste && a.z1 < Largo) MuroX(g, a.z1, 0f, 10f, y, "ParedBlanca");
            if (!a.oeste && a.z1 <= 56f) MuroX(g, a.z1, 14f, Ancho, y, "ParedBlanca");
            Mobiliario(g, a, y);
            // Luz del ambiente con luminarias fluorescentes de doble tubo.
            Vector3 c = new Vector3(a.oeste ? 5f : 19f, y + 2.9f, (a.z0 + a.z1) / 2f);
            lucesNormales.Add(Luz("Luz_" + a.nombre, c, new Color(1f, 0.97f, 0.9f), 2.2f, 11f, g));
            float largoAmb = a.z1 - a.z0;
            int nLum = largoAmb > 15f ? 3 : 2;
            for (int k = 0; k < nLum; k++)
                Fluorescente(g, new Vector3(c.x, y + 3f, a.z0 + largoAmb * (k + 0.5f) / nLum), false);
        }
        // Muro sur de la banda este (contra la escalera sur): z=10 ya lo cubren las aulas; muro norte de escalera sur:
        MuroX(g, 10f, 14f, Ancho, y, "ParedBlanca");
        // Muros del pasillo (oeste X=10, este X=14). Las escaleras dejan un hueco en su descanso activo.
        MuroZ(g, 10f, 0f, Largo, y, "ParedBlanca", oesteHuecos.ToArray());
        bool impar2 = p % 2 == 1;
        Vector2 accesoSur = p == 0 ? new Vector2(0.2f, 2f) : (impar2 ? new Vector2(8f, 9.8f) : new Vector2(0.2f, 2f));
        Vector2 accesoNorte = p == 0 ? new Vector2(64f, 65.8f) : (impar2 ? new Vector2(56.2f, 58f) : new Vector2(64f, 65.8f));
        esteHuecos.Add(accesoSur); esteHuecos.Add(accesoNorte);
        MuroZ(g, 14f, 0f, Largo, y, "ParedBlanca", esteHuecos.ToArray());
        DetallesPasillo(g, y, oesteHuecos, esteHuecos);
        // Cielo raso blanco plano (deja libres los huecos de las escaleras).
        Caja("CieloRaso_Oeste", new Vector3(0.1f, y + 3.02f, 0.1f), new Vector3(9.9f, y + 3.05f, Largo - 0.1f), "Techo", g, false);
        Caja("CieloRaso_Este", new Vector3(14.1f, y + 3.02f, 10.1f), new Vector3(Ancho - 0.1f, y + 3.05f, 55.9f), "Techo", g, false);

        // Luces del pasillo cada 11 m.
        for (float z = 5.5f; z < Largo; z += 11f)
        {
            Vector3 c = new Vector3(12f, y + 2.9f, z);
            lucesNormales.Add(Luz("Luz_Pasillo", c, new Color(1f, 0.97f, 0.9f), 1.8f, 9f, g));
            Fluorescente(g, new Vector3(12f, y + 3f, z - 2.7f), true);
            Fluorescente(g, new Vector3(12f, y + 3f, z), true);
            Fluorescente(g, new Vector3(12f, y + 3f, z + 2.7f), true);
        }
        // Luces de emergencia (se encienden al cortar la luz) y balizas rojas de alarma.
        foreach (float z in new[] { 8f, 25f, 41f, 58f })
        {
            var le = Luz("Luz_Emergencia", new Vector3(12f, y + 2.7f, z), new Color(1f, 0.85f, 0.6f), 1.2f, 10f, g);
            lucesEmergencia.Add(le);
            CajaCentro("Equipo_LuzEmergencia", new Vector3(10.15f, y + 2.6f, z), new Vector3(0.12f, 0.15f, 0.5f), "Linea", g, false);
        }
        foreach (float z in new[] { 16f, 50f })
        {
            lucesAlarma.Add(Luz("Baliza_Alarma", new Vector3(12f, y + 2.8f, z), new Color(1f, 0.1f, 0.05f), 0f, 12f, g));
            CajaCentro("Baliza", new Vector3(13.85f, y + 2.7f, z), new Vector3(0.15f, 0.2f, 0.2f), "Rojo", g, false);
        }
        // Señales de salida sobre los accesos a las escaleras.
        senalesSur.Add(Senal(g, new Vector3(13.85f, y + 2.45f, (accesoSur.x + accesoSur.y) / 2f), Quaternion.Euler(0f, -90f, 0f), "Senal_EscaleraSur_" + p));
        Senal(g, new Vector3(13.85f, y + 2.45f, (accesoNorte.x + accesoNorte.y) / 2f), Quaternion.Euler(0f, -90f, 0f), "Senal_EscaleraNorte_" + p);
        if (p == 0)
        {
            Senal(g, new Vector3(12f, y + 2.45f, 65.85f), Quaternion.Euler(0f, 180f, 0f), "Senal_SalidaPrincipal");
            Senal(g, new Vector3(23.85f, y + 2.45f, 51f), Quaternion.Euler(0f, -90f, 0f), "Senal_SalidaEste");
            senalesSur.Add(Senal(g, new Vector3(16.5f, y + 2.45f, 0.15f), Quaternion.identity, "Senal_SalidaEmergencia"));
        }
        // Losa/cielo raso del último piso.
        if (p == 3) Caja("Losa_Techo", new Vector3(0f, Y(4) - 0.25f, 0f), new Vector3(Ancho, Y(4), Largo), "Techo", g);
    }

    static SenalSalida Senal(Transform g, Vector3 pos, Quaternion rot, string nombre)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nombre;
        go.transform.SetParent(g, false);
        go.transform.position = pos;
        go.transform.rotation = rot;
        go.transform.localScale = new Vector3(1.1f, 0.35f, 0.06f);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = matSenal != null ? matSenal : mats["Ayuda"];
        var s = go.AddComponent<SenalSalida>();
        // El frente de la señal mira hacia rot * Vector3.forward; el texto queda delante del panel.
        var t = Texto3D("SALIDA", pos + rot * new Vector3(0f, 0f, 0.04f), rot * Quaternion.Euler(0f, 180f, 0f), 2.2f, Color.white, g);
        var luz = Luz("Luz_Senal", pos + rot * new Vector3(0f, -0.3f, 0.3f), Color.green, 0.6f, 3f, go.transform);
        Set(s, "panel", r);
        Set(s, "texto", t);
        Set(s, "luzSenal", luz);
        senales.Add(s);
        return s;
    }

    // Hoja de madera café oscuro abierta contra el marco, con vidrio vertical angosto (sin colisión).
    static void HojaPuerta(Transform g, float xMuro, float zBorde, float haciaDentro, float y, bool oeste, float anchoHoja)
    {
        float lado = oeste ? -1f : 1f;
        float z = zBorde + haciaDentro * 0.03f;
        Caja("Puerta_Madera_Abierta", new Vector3(xMuro + lado * 0.1f, y, z - 0.025f), new Vector3(xMuro + lado * (0.1f + anchoHoja), y + 2.2f, z + 0.025f), "Madera", g, false);
        CajaCentro("Vidrio_Vertical", new Vector3(xMuro + lado * (0.1f + anchoHoja * 0.7f), y + 1.35f, z), new Vector3(0.12f, 0.9f, 0.06f), "Vidrio", g, false);
    }

    static void PuertaMadera(Transform g, float xMuro, float zCentro, float y, bool oeste)
    {
        HojaPuerta(g, xMuro, zCentro + AnchoPuerta / 2f, -1f, y, oeste, 0.9f);
    }

    // Puerta doble (laboratorios y auditorio).
    static void PuertaDoble(Transform g, float xMuro, float zCentro, float y, bool oeste)
    {
        HojaPuerta(g, xMuro, zCentro + AnchoPuerta / 2f, -1f, y, oeste, 0.78f);
        HojaPuerta(g, xMuro, zCentro - AnchoPuerta / 2f, 1f, y, oeste, 0.78f);
    }

    // Placa azul cuadrada sobre la puerta (236 / número) visible desde el pasillo.
    static void PlacaPuerta(Transform g, Ambiente236 a, float xMuro, float zPuerta, float y)
    {
        bool esAula = a.nombre.StartsWith("Aula 236-");
        float ancho = esAula ? 0.45f : 1.5f;
        float xc = a.oeste ? xMuro + 0.12f : xMuro - 0.12f;
        CajaCentro("Placa_Azul", new Vector3(xc, y + 2.62f, zPuerta), new Vector3(0.03f, 0.4f, ancho), "PlacaAzul", g, false);
        string txt = esAula ? "236\n" + a.nombre.Substring(9) : a.nombre;
        var t = Texto3D(txt, new Vector3(a.oeste ? xc + 0.025f : xc - 0.025f, y + 2.62f, zPuerta), Quaternion.Euler(0f, a.oeste ? -90f : 90f, 0f), 1.4f, Color.white, g);
        t.rectTransform.sizeDelta = new Vector2(ancho - 0.04f, 0.38f);
        t.enableAutoSizing = true; t.fontSizeMin = 0.2f; t.fontSizeMax = 1.4f;
    }

    // Mural (pizarra de avisos) azul angosto junto a la puerta.
    static void Mural(Transform g, bool oeste, float xMuro, float z, float y)
    {
        float xc = oeste ? xMuro + 0.12f : xMuro - 0.12f;
        CajaCentro("Mural_Azul", new Vector3(xc, y + 1.5f, z), new Vector3(0.03f, 1.0f, 0.5f), "MuralAzul", g, false);
        for (int i = 0; i < 3; i++)
            CajaCentro("Aviso_Papel", new Vector3(oeste ? xc + 0.02f : xc - 0.02f, y + 1.22f + i * 0.28f, z + (i % 2 == 0 ? -0.08f : 0.08f)), new Vector3(0.01f, 0.2f, 0.16f), "Linea", g, false);
    }

    // Luminaria fluorescente de doble tubo; los tubos se apagan con el corte de luz.
    static void Fluorescente(Transform g, Vector3 c, bool alongZ)
    {
        Vector3 caja = alongZ ? new Vector3(0.32f, 0.05f, 1.25f) : new Vector3(1.25f, 0.05f, 0.32f);
        CajaCentro("Luminaria_Fluorescente", c, caja, "Techo", g, false);
        Vector3 sep = alongZ ? new Vector3(0.08f, 0f, 0f) : new Vector3(0f, 0f, 0.08f);
        Vector3 tubo = alongZ ? new Vector3(0.035f, 0.035f, 1.2f) : new Vector3(1.2f, 0.035f, 0.035f);
        foreach (float s in new[] { -1f, 1f })
            lamparas.Add(CajaCentro("Tubo_Fluorescente", c + sep * s + Vector3.down * 0.04f, tubo, "Lampara", g, false).GetComponent<Renderer>());
    }

    // Pasillo interior cerrado: zócalo gris oscuro, ventanas altas (transom) con marco de aluminio
    // y tuberías rojas contra incendio en las esquinas y a lo largo del cielo raso.
    static void DetallesPasillo(Transform g, float y, List<Vector2> huecosOeste, List<Vector2> huecosEste)
    {
        Transform d = Grupo("Detalles_Pasillo", g);
        foreach (var (xCara, huecos) in new[] { (10.115f, huecosOeste), (13.885f, huecosEste) })
        {
            foreach (Vector2 s in Segmentos(0.1f, Largo - 0.1f, huecos, 0f))
                CajaCentro("Zocalo_Gris", new Vector3(xCara, y + 0.06f, (s.x + s.y) / 2f), new Vector3(0.03f, 0.12f, s.y - s.x), "Zocalo", d, false);
            foreach (Vector2 s in Segmentos(0.4f, Largo - 0.4f, huecos, 0.45f))
            {
                float L = s.y - s.x;
                if (L < 1f) continue;
                int n = Mathf.CeilToInt(L / 2.8f);
                float w = L / n;
                for (int k = 0; k < n; k++)
                {
                    float zc = s.x + w * (k + 0.5f);
                    CajaCentro("Ventana_Alta", new Vector3(xCara, y + 2.68f, zc), new Vector3(0.02f, 0.4f, w - 0.12f), "Vidrio", d, false);
                    CajaCentro("Marco_Aluminio", new Vector3(xCara, y + 2.46f, zc), new Vector3(0.035f, 0.04f, w - 0.08f), "Aluminio", d, false);
                    CajaCentro("Marco_Aluminio", new Vector3(xCara, y + 2.9f, zc), new Vector3(0.035f, 0.04f, w - 0.08f), "Aluminio", d, false);
                }
            }
        }
        foreach (float zc in new[] { 0.3f, Largo - 0.3f })
            foreach (float xc in new[] { 10.3f, 13.7f })
                Tubo("Tuberia_Incendio", new Vector3(xc, y, zc), new Vector3(xc, y + 3.02f, zc), 0.1f, "TuberiaRoja", d);
        Tubo("Tuberia_Incendio_Cielo", new Vector3(13.7f, y + 2.95f, 0.3f), new Vector3(13.7f, y + 2.95f, Largo - 0.3f), 0.1f, "TuberiaRoja", d);
    }

    static void Fachada(Transform g, int p, float y)
    {
        Transform f = Grupo("Fachada", g);
        foreach (bool oeste in new[] { true, false })
        {
            float xo = oeste ? -0.13f : Ancho + 0.13f;
            var huecos = new List<Vector2>();
            if (!oeste && p == 0) huecos.Add(new Vector2(48.6f, 53.4f));   // salida al patio
            foreach (Vector2 seg in Segmentos(-0.1f, Largo + 0.1f, huecos, 0f))
                CajaCentro("Antepecho_Gris", new Vector3(xo, y + 0.7f, (seg.x + seg.y) / 2f), new Vector3(0.06f, 1.9f, seg.y - seg.x), "Fachada", f, false);
            CajaCentro("Viga_Gris", new Vector3(xo, y + 2.85f, Largo / 2f), new Vector3(0.06f, 0.4f, Largo + 0.2f), "Fachada", f, false);
            for (float z = 0.3f; z + 2.1f < Largo; z += 2.2f)
            {
                if (huecos.Any(h => z + 2.1f > h.x && z < h.y)) continue;
                float zc = z + 1.05f;
                if (oeste && z + 2.1f <= 11f)
                {
                    // Celosía de aluminio (ventana de baño).
                    CajaCentro("Fondo_Celosia", new Vector3(xo, y + 2.15f, zc), new Vector3(0.03f, 1f, 2.1f), "Vidrio", f, false);
                    for (int k = 0; k < 6; k++)
                    {
                        var lama = CajaCentro("Lama_Celosia", new Vector3(xo - 0.04f, y + 1.72f + k * 0.17f, zc), new Vector3(0.12f, 0.025f, 2.05f), "Aluminio", f, false);
                        lama.transform.rotation = Quaternion.Euler(0f, 0f, -30f);
                    }
                }
                else CajaCentro("Franja_Ventana", new Vector3(xo, y + 2.15f, zc), new Vector3(0.04f, 1f, 2.1f), "Vidrio", f, false);
                CajaCentro("Montante_Aluminio", new Vector3(xo + (oeste ? -0.02f : 0.02f), y + 2.15f, z - 0.05f), new Vector3(0.05f, 1.05f, 0.08f), "Aluminio", f, false);
            }
        }
        foreach (float zo in new[] { -0.13f, Largo + 0.13f })
            CajaCentro("Viga_Gris", new Vector3(Ancho / 2f, y + 2.85f, zo), new Vector3(Ancho + 0.3f, 0.4f, 0.06f), "Fachada", f, false);
        if (p == 0)
        {
            var t = Texto3D("FICCT - FACULTAD DE INGENIERÍA EN CIENCIAS DE LA COMPUTACIÓN Y TELECOMUNICACIONES", new Vector3(12f, y + 2.85f, Largo + 0.17f), Quaternion.Euler(0f, 180f, 0f), 2.4f, new Color(0.05f, 0.2f, 0.6f), f);
            t.rectTransform.sizeDelta = new Vector2(22f, 0.4f);
            t.enableAutoSizing = true; t.fontSizeMin = 0.5f; t.fontSizeMax = 2.4f;
        }
    }

    static void Mobiliario(Transform g, Ambiente236 a, float y)
    {
        float x0 = a.oeste ? 0.8f : 15.2f, x1 = a.oeste ? 8.4f : 22.6f;   // deja libre 1.4 m junto a la puerta
        float z0 = a.z0 + 1.2f, z1 = a.z1 - 3.2f;
        float xPizarra = a.oeste ? 0.12f : Ancho - 0.12f;
        float zc = (a.z0 + a.z1) / 2f;
        if (a.tipo == "aula" || a.tipo == "lab")
        {
            CajaCentro("Pizarra_Blanca", new Vector3(xPizarra, y + 1.4f, zc), new Vector3(0.05f, 1.1f, 4f), "PizarraBlanca", g, false);
            VentanasInteriores(g, a, y, zc - 2.2f, zc + 2.2f, true);
            CajaCentro("Aire_Split", new Vector3(a.oeste ? 9.75f : 14.25f, y + 2.6f, zc), new Vector3(0.22f, 0.3f, 1.0f), "AireAC", g, false);
        }
        else if (a.tipo == "oficina" || a.tipo == "auditorio") VentanasInteriores(g, a, y, -10f, -9f, a.tipo == "auditorio");
        switch (a.tipo)
        {
            case "aula":
                for (float x = x0 + 1.2f; x < x1 - 0.5f; x += 1.6f)
                    for (float z = z0; z < z1; z += 1.5f)
                    {
                        CajaCentro("Pupitre", new Vector3(x, y + 0.72f, z), new Vector3(0.6f, 0.04f, 0.5f), "Metal", g);
                        CajaCentro("Asiento", new Vector3(x + (a.oeste ? 0.45f : -0.45f), y + 0.42f, z), new Vector3(0.4f, 0.42f, 0.4f), "AsientoAzul", g);
                    }
                break;
            case "lab":
            {
                float sg = a.oeste ? 1f : -1f;   // los alumnos miran a la pizarra (muro exterior)
                CajaCentro("Rack_Red", new Vector3(a.oeste ? 0.5f : Ancho - 0.5f, y + 1.0f, a.z0 + 0.7f), new Vector3(0.6f, 2.0f, 0.8f), "Rack", g);
                for (int k = 0; k < 4; k++)
                    CajaCentro("Switch_Rack", new Vector3(a.oeste ? 0.81f : Ancho - 0.81f, y + 1.2f + k * 0.15f, a.z0 + 0.7f), new Vector3(0.02f, 0.05f, 0.6f), k % 2 == 0 ? "Linea" : "AsientoAzul", g, false);
                for (float x = x0 + 1.5f; x < x1 - 0.5f; x += 2.4f)
                    for (float z = a.z0 + 4f; z < a.z1 - 4f; z += 4f)
                    {
                        CajaCentro("Mesa_Computo", new Vector3(x, y + 0.75f, z), new Vector3(0.8f, 0.05f, 3f), "Metal", g);
                        for (float dz = -1f; dz <= 1f; dz += 1f)
                        {
                            CajaCentro("Monitor", new Vector3(x - sg * 0.2f, y + 1.0f, z + dz), new Vector3(0.05f, 0.35f, 0.5f), "Monitor", g, false);
                            CajaCentro("Teclado", new Vector3(x + sg * 0.15f, y + 0.785f, z + dz), new Vector3(0.15f, 0.02f, 0.4f), "Monitor", g, false);
                            CajaCentro("Torre_PC", new Vector3(x - sg * 0.1f, y + 0.22f, z + dz + 0.32f), new Vector3(0.45f, 0.44f, 0.2f), "TorrePC", g, false);
                            CajaCentro("Silla_Asiento", new Vector3(x + sg * 0.7f, y + 0.45f, z + dz), new Vector3(0.45f, 0.08f, 0.45f), "Silla", g, false);
                            CajaCentro("Silla_Respaldo", new Vector3(x + sg * 0.92f, y + 0.75f, z + dz), new Vector3(0.05f, 0.55f, 0.45f), "Silla", g, false);
                        }
                    }
                break;
            }
            case "auditorio":
                CajaCentro("Escenario", new Vector3(a.oeste ? 1.5f : 22.5f, y + 0.2f, zc), new Vector3(2.6f, 0.4f, 12f), "Madera", g);
                for (float x = 4.5f; x < 8.6f; x += 1.2f)
                    for (float z = a.z0 + 2f; z < a.z1 - 3.5f; z += 0.9f)
                        CajaCentro("Butaca", new Vector3(x, y + 0.45f, z), new Vector3(0.5f, 0.9f, 0.5f), "AsientoAzul", g);
                break;
            case "oficina":
                CajaCentro("Escritorio", new Vector3((x0 + x1) / 2f, y + 0.75f, zc), new Vector3(1.6f, 0.05f, 2.8f), "Madera", g);
                CajaCentro("Estante", new Vector3(a.oeste ? 0.4f : 23.6f, y + 1f, a.z0 + 2f), new Vector3(0.5f, 2f, 2.5f), "Madera", g);
                break;
            case "banos":
                Banos(g, a, y);
                break;
            case "vestibulo":
                CajaCentro("Banca", new Vector3(a.oeste ? 1.5f : 22.5f, y + 0.25f, zc), new Vector3(0.6f, 0.5f, 3f), "Madera", g);
                if (a.oeste) Texto3D("FICCT - UAGRM  Módulo 236", new Vector3(0.15f, y + 2.2f, zc), Quaternion.Euler(0f, -90f, 0f), 3f, new Color(0.1f, 0.2f, 0.6f), g);
                break;
        }
    }

    // Ventanas altas en el muro exterior (marco de aluminio) con cortinas azul oscuro.
    static void VentanasInteriores(Transform g, Ambiente236 a, float y, float sinVentana0, float sinVentana1, bool cortinas)
    {
        float xi = a.oeste ? 0.115f : Ancho - 0.115f;
        float xcor = a.oeste ? 0.17f : Ancho - 0.17f;
        foreach (Vector2 t in Segmentos(a.z0 + 0.4f, a.z1 - 0.4f, new[] { new Vector2(sinVentana0, sinVentana1) }, 0.1f))
        {
            float L = t.y - t.x, m = (t.x + t.y) / 2f;
            if (L < 0.8f) continue;
            CajaCentro("Ventana_Interior", new Vector3(xi, y + 2.15f, m), new Vector3(0.02f, 1.0f, L), "Vidrio", g, false);
            CajaCentro("Marco_Aluminio", new Vector3(xi, y + 1.63f, m), new Vector3(0.03f, 0.05f, L), "Aluminio", g, false);
            CajaCentro("Marco_Aluminio", new Vector3(xi, y + 2.67f, m), new Vector3(0.03f, 0.05f, L), "Aluminio", g, false);
            if (!cortinas) continue;
            CajaCentro("Cortina_Azul", new Vector3(xcor, y + 2.1f, t.x + L * 0.175f), new Vector3(0.03f, 1.2f, L * 0.35f), "Cortina", g, false);
            CajaCentro("Cortina_Azul", new Vector3(xcor, y + 2.1f, t.y - L * 0.175f), new Vector3(0.03f, 1.2f, L * 0.35f), "Cortina", g, false);
        }
    }

    // Baño al fondo del piso: azulejo blanco brillante, piso oscuro, cubículos metálicos gris claro,
    // mesón de granito con lavamanos y espejo, y ventana de celosía.
    static void Banos(Transform g, Ambiente236 a, float y)
    {
        float X(float u) => a.oeste ? u : Ancho - u;   // u = distancia desde el muro exterior
        Transform b = Grupo("Detalle_" + a.nombre, g);
        float z0 = a.z0, z1 = a.z1, zp = a.z1 - 2f;
        Caja("Piso_Ceramica_Oscura", new Vector3(X(0.1f), y, z0 + 0.1f), new Vector3(X(9.9f), y + 0.01f, z1 - 0.1f), "PisoBano", b, false);
        Caja("Azulejo", new Vector3(X(0.1f), y, z0 + 0.1f), new Vector3(X(0.13f), y + 2.4f, z1 - 0.1f), "AzulejoBlanco", b, false);
        Caja("Azulejo", new Vector3(X(0.1f), y, z0 + 0.1f), new Vector3(X(9.9f), y + 2.4f, z0 + 0.13f), "AzulejoBlanco", b, false);
        Caja("Azulejo", new Vector3(X(0.1f), y, z1 - 0.13f), new Vector3(X(9.9f), y + 2.4f, z1 - 0.1f), "AzulejoBlanco", b, false);
        Caja("Azulejo", new Vector3(X(9.87f), y, z0 + 0.1f), new Vector3(X(9.9f), y + 2.4f, zp - AnchoPuerta / 2f), "AzulejoBlanco", b, false);
        Caja("Azulejo", new Vector3(X(9.87f), y, zp + AnchoPuerta / 2f), new Vector3(X(9.9f), y + 2.4f, z1 - 0.1f), "AzulejoBlanco", b, false);
        for (int k = 0; k <= 4; k++)
        {
            float z = z0 + 0.9f + k * 1.35f;
            Caja("Division_Cubiculo", new Vector3(X(0.13f), y + 0.15f, z - 0.02f), new Vector3(X(1.7f), y + 2.0f, z + 0.02f), "Cubiculo", b);
        }
        for (int k = 0; k < 4; k++)
        {
            float z = z0 + 0.9f + k * 1.35f + 0.675f;
            CajaCentro("Inodoro", new Vector3(X(0.45f), y + 0.2f, z), new Vector3(0.5f, 0.4f, 0.4f), "Inodoro", b, false);
            CajaCentro("Puerta_Cubiculo", new Vector3(X(1.7f), y + 1.07f, z - 0.35f), new Vector3(0.03f, 1.75f, 0.6f), "Cubiculo", b, false);
        }
        Caja("Meson_Granito", new Vector3(X(3.5f), y + 0.82f, z0 + 0.13f), new Vector3(X(8.0f), y + 0.9f, z0 + 0.7f), "Granito", b);
        Caja("Faldon_Meson", new Vector3(X(3.5f), y + 0.6f, z0 + 0.65f), new Vector3(X(8.0f), y + 0.82f, z0 + 0.7f), "Granito", b, false);
        foreach (float u in new[] { 4.4f, 5.75f, 7.1f })
        {
            CajaCentro("Lavamanos", new Vector3(X(u), y + 0.91f, z0 + 0.42f), new Vector3(0.45f, 0.03f, 0.35f), "Inodoro", b, false);
            CajaCentro("Grifo", new Vector3(X(u), y + 1.0f, z0 + 0.2f), new Vector3(0.04f, 0.15f, 0.04f), "Aluminio", b, false);
        }
        Caja("Espejo", new Vector3(X(3.6f), y + 1.15f, z0 + 0.13f), new Vector3(X(7.9f), y + 2.05f, z0 + 0.15f), "Espejo", b, false);
        // Celosía alta en el muro exterior.
        CajaCentro("Ventana_Celosia", new Vector3(X(0.14f), y + 2.15f, z0 + 5f), new Vector3(0.02f, 0.9f, 7f), "Vidrio", b, false);
        for (int k = 0; k < 5; k++)
        {
            var lama = CajaCentro("Lama_Celosia", new Vector3(X(0.2f), y + 1.8f + k * 0.17f, z0 + 5f), new Vector3(0.1f, 0.02f, 7f), "Aluminio", b, false);
            lama.transform.rotation = Quaternion.Euler(0f, 0f, a.oeste ? 30f : -30f);
        }
    }

    // Escaleras de rampa en dos carriles (A junto al pasillo, B junto a la fachada) con muro central.
    static void Escalera(bool sur)
    {
        Transform g = Grupo(sur ? "Escalera_Sur" : "Escalera_Norte");
        float Zr(float z) => sur ? z : Largo - z;   // espejo para la escalera norte
        float xA0 = 14f, xA1 = 18.5f, xB0 = 19.5f, xB1 = 24f;
        for (int k = 0; k < 3; k++)
        {
            bool carrilA = k % 2 == 0;
            float xa = carrilA ? xA0 : xB0, xb = carrilA ? xA1 : xB1;
            float zIni = carrilA ? Zr(2f) : Zr(8f), zFin = carrilA ? Zr(8f) : Zr(2f);
            Vector3 abajo = new Vector3((xa + xb) / 2f, Y(k), zIni);
            Vector3 arriba = new Vector3((xa + xb) / 2f, Y(k + 1), zFin);
            Vector3 dir = arriba - abajo;
            Quaternion rot = Quaternion.LookRotation(dir.normalized);
            var rampa = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rampa.name = "Rampa_" + NombrePiso[k] + "_a_" + NombrePiso[k + 1];
            rampa.transform.SetParent(g, false);
            rampa.transform.rotation = rot;
            rampa.transform.position = (abajo + arriba) / 2f - rot * Vector3.up * 0.1f;
            rampa.transform.localScale = new Vector3(xb - xa, 0.2f, dir.magnitude + 0.2f);
            rampa.GetComponent<Renderer>().sharedMaterial = mats["Terrazo"];   // terrazo gris moteado
            // Peldaños visuales sobre la rampa.
            int peldanos = 18;
            for (int i = 0; i < peldanos; i++)
            {
                Vector3 pos = Vector3.Lerp(abajo, arriba, (i + 0.5f) / peldanos);
                CajaCentro("Peldano_Terrazo", pos + Vector3.up * 0.012f, new Vector3(xb - xa, 0.025f, 0.06f), "Nariz", g, false);
            }
            // NavMeshLink a lo largo de la rampa (refuerzo para los NavMeshAgent).
            var linkGO = new GameObject("NavMeshLink_" + rampa.name);
            linkGO.transform.SetParent(g, false);
            var link = linkGO.AddComponent<NavMeshLink>();
            link.startPoint = abajo - dir.normalized * 0.3f;
            link.endPoint = arriba + dir.normalized * 0.3f;
            link.width = 1.5f;
            link.bidirectional = true;
            // Pasamanos metálicos a ambos lados del tramo, con soportes.
            foreach (float xr in new[] { carrilA ? xA1 - 0.08f : xB0 + 0.08f, carrilA ? xA0 + 0.08f : xB1 - 0.08f })
            {
                Vector3 p0 = new Vector3(xr, abajo.y + 0.95f, abajo.z), p1 = new Vector3(xr, arriba.y + 0.95f, arriba.z);
                Tubo("Pasamanos_Metal", p0, p1, 0.05f, "Metal", g);
                for (int k2 = 0; k2 <= 4; k2++)
                {
                    Vector3 q = Vector3.Lerp(p0, p1, k2 / 4f);
                    Tubo("Soporte_Pasamanos", q + Vector3.down * 0.95f, q, 0.03f, "Metal", g);
                }
            }
        }
        for (int k = 0; k < 4; k++)
        {
            // Muro central entre carriles (piso completo) para que nadie caiga entre rampas.
            float z0 = Mathf.Min(Zr(2f), Zr(8f)), z1 = Mathf.Max(Zr(2f), Zr(8f));
            if (k < 3) Caja("Muro_Central", new Vector3(xA1, Y(k), z0), new Vector3(xB0, Y(k) + AlturaPiso, z1), "ParedBlanca", g);
        }
        // Barandal del último descanso (carril B no sigue subiendo).
        float zb = Zr(8f);
        Caja("Barandal_Descanso", new Vector3(xB0, Y(3), zb - 0.05f), new Vector3(xB1, Y(3) + 1.1f, zb + 0.05f), "Barandal", g);
    }

    // Azotea plana de concreto con parapeto perimetral (bloque rectangular, sin techo de teja).
    static void Techo()
    {
        Transform g = Grupo("Azotea_Plana");
        float y = Y(4);
        const float v = 0.3f, e = 0.25f, alto = 1.1f;
        Caja("Losa_Azotea", new Vector3(-v, y, -v), new Vector3(Ancho + v, y + 0.2f, Largo + v), "LosaAzotea", g, false);
        float y0 = y + 0.2f, y1 = y0 + alto;
        Caja("Parapeto_Oeste", new Vector3(-v, y0, -v), new Vector3(-v + e, y1, Largo + v), "Fachada", g, false);
        Caja("Parapeto_Este", new Vector3(Ancho + v - e, y0, -v), new Vector3(Ancho + v, y1, Largo + v), "Fachada", g, false);
        Caja("Parapeto_Sur", new Vector3(-v, y0, -v), new Vector3(Ancho + v, y1, -v + e), "Fachada", g, false);
        Caja("Parapeto_Norte", new Vector3(-v, y0, Largo + v - e), new Vector3(Ancho + v, y1, Largo + v), "Fachada", g, false);
        Caja("Remate_Parapeto", new Vector3(-v - 0.05f, y1, -v - 0.05f), new Vector3(Ancho + v + 0.05f, y1 + 0.06f, -v + e + 0.05f), "Aluminio", g, false);
        Caja("Remate_Parapeto", new Vector3(-v - 0.05f, y1, Largo + v - e - 0.05f), new Vector3(Ancho + v + 0.05f, y1 + 0.06f, Largo + v + 0.05f), "Aluminio", g, false);
        Caja("Remate_Parapeto", new Vector3(-v - 0.05f, y1, -v), new Vector3(-v + e + 0.05f, y1 + 0.06f, Largo + v), "Aluminio", g, false);
        Caja("Remate_Parapeto", new Vector3(Ancho + v - e - 0.05f, y1, -v), new Vector3(Ancho + v + 0.05f, y1 + 0.06f, Largo + v), "Aluminio", g, false);
        // Casetas de escalera, tanque de agua y condensadores de aire acondicionado.
        Caja("Caseta_Escalera_Sur", new Vector3(14f, y0, 0f), new Vector3(Ancho, y0 + 2.4f, 10f), "Fachada", g, false);
        Caja("Caseta_Escalera_Norte", new Vector3(14f, y0, 56f), new Vector3(Ancho, y0 + 2.4f, Largo), "Fachada", g, false);
        CajaCentro("Tanque_Agua", new Vector3(19f, y0 + 3.4f, 61f), new Vector3(2.2f, 2f, 2.2f), "Linea", g, false);
        for (int i = 0; i < 6; i++)
            CajaCentro("Condensador_AC", new Vector3(3f, y0 + 0.4f, 14f + i * 7f), new Vector3(0.9f, 0.8f, 0.9f), "Metal", g, false);
    }

    static NavMeshSurface HornearNavMesh()
    {
        var go = new GameObject("NavMesh_Surface");
        var s = go.AddComponent<NavMeshSurface>();
        s.collectObjects = CollectObjects.All;
        s.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        s.BuildNavMesh();
        if (!AssetDatabase.IsValidFolder("Assets/Scenes/Escenario")) AssetDatabase.CreateFolder("Assets/Scenes", "Escenario");
        AssetDatabase.DeleteAsset(RutaNavMesh);
        if (s.navMeshData != null) AssetDatabase.CreateAsset(s.navMeshData, RutaNavMesh);
        return s;
    }

    // ------------------------------------------------------------------ jugador
    static InputActionReference Accion(string nombre)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/InputSystem_Actions.inputactions"))
            if (o is InputActionReference r && r.action != null && r.action.name == nombre && r.action.actionMap.name == "Player") return r;
        return null;
    }

    static GameObject CrearJugador(Vector3 pos, out Camera camara)
    {
        var j = new GameObject("Jugador");
        j.transform.position = pos;
        j.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        var cc = j.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.4f; cc.slopeLimit = 50f;
        var camGO = new GameObject("Camara");
        camGO.tag = "MainCamera";
        camGO.transform.SetParent(j.transform, false);
        camGO.transform.localPosition = new Vector3(0f, 1.65f, 0f);
        camara = camGO.AddComponent<Camera>();
        camara.nearClipPlane = 0.05f;
        camGO.AddComponent<AudioListener>();

        var ctrl = j.AddComponent<ControladorPrimeraPersona>();
        Set(ctrl, "camara", camGO.transform);
        Set(ctrl, "accionMover", Accion("Move"));
        Set(ctrl, "accionMirar", Accion("Look"));
        Set(ctrl, "accionCorrer", Accion("Sprint"));
        Set(ctrl, "accionAgacharse", Accion("Crouch"));

        var inter = j.AddComponent<InteraccionJugador>();
        Set(inter, "camara", camara);
        Set(inter, "accionInteractuar", Accion("Interact"));

        var lim = j.AddComponent<LimiteEscenario>();
        Set(lim, "controlador", ctrl);
        Set(lim, "limites", new Bounds(new Vector3(30f, 10f, 35f), new Vector3(120f, 40f, 130f)));

        // Llamas en la vista y sonido de quemadura.
        var llamas = new GameObject("LlamasEnVista").AddComponent<ParticleSystem>();
        llamas.transform.SetParent(camGO.transform, false);
        llamas.transform.localPosition = new Vector3(0f, -0.6f, 0.6f);
        ConfigurarParticulas(llamas, new Color(1f, 0.45f, 0.05f), 0.25f, 40f, 1.5f, 0.6f, false);
        var sonido = j.AddComponent<AudioSource>();
        sonido.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Fuego.wav");
        sonido.loop = true; sonido.playOnAwake = false;

        var salud = j.AddComponent<SaludJugador>();
        Set(salud, "controlador", ctrl);
        Set(salud, "llamasEnVista", llamas);
        Set(salud, "sonidoQuemadura", sonido);
        return j;
    }

    static void ConfigurarParticulas(ParticleSystem ps, Color color, float tam, float tasa, float vel, float vida, bool reproducir, Material mat = null)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = reproducir;
        main.startColor = color;
        main.startSize = tam;
        main.startSpeed = vel;
        main.startLifetime = vida;
        main.loop = true;
        main.maxParticles = 600;
        var em = ps.emission;
        em.rateOverTime = tasa;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 15f;
        sh.radius = 0.1f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        Material m = mat != null ? mat : AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/Mat_Humo.mat");
        if (m != null) r.sharedMaterial = m;
    }

    // ------------------------------------------------------------------ incendio
    static Fuego NuevoFuego(string nombre, Vector3 pos, bool pequeno, float escala)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Fuego.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = nombre + (pequeno ? " (pequeño)" : " (GRANDE)");
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * escala;
        var f = go.GetComponent<Fuego>();
        Set(f, "esFuegoPequeno", pequeno);
        Set(f, "vidaFuego", pequeno ? 100f : 1000f);
        return f;
    }

    static ZonaHumo NuevoHumo(string nombre, Vector3 min, Vector3 max, float dano)
    {
        var go = new GameObject(nombre);
        go.transform.position = (min + max) / 2f;
        var caja = go.AddComponent<BoxCollider>();
        caja.size = max - min;
        caja.isTrigger = true;
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        var ps = new GameObject("Particulas_Humo").AddComponent<ParticleSystem>();
        ps.transform.SetParent(go.transform, false);
        ps.transform.localPosition = new Vector3(0f, (max.y - min.y) / 2f - 0.3f, 0f);
        ps.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ConfigurarParticulas(ps, new Color(0.3f, 0.3f, 0.3f, 0.6f), 2.5f, 25f, 0.4f, 6f, false);
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(max.x - min.x, max.z - min.z, 0.5f);
        var zona = go.AddComponent<ZonaHumo>();
        Set(zona, "particulas", ps);
        Set(zona, "danoPorSegundo", dano);
        return zona;
    }

    static PropagadorIncendio propagador;
    static ZonaHumo humoPasilloP2, humoPasilloP3;

    static void CrearIncendio()
    {
        var g = new GameObject("Incendio").transform;
        // Foco inicial: Laboratorio de Cómputo 1 (Piso 3, último piso) con dos fuegos grandes.
        Vector3 lab3 = CentroAmbiente(3, "Cómputo 1");
        var grande1 = NuevoFuego("Fuego_LabComputo1_A", lab3 + new Vector3(1.5f, 0f, -6f), false, 1.6f);
        var grande2 = NuevoFuego("Fuego_LabComputo1_B", lab3 + new Vector3(1.5f, 0f, 5f), false, 1.6f);
        var basurero = NuevoFuego("Fuego_Basurero_P1", new Vector3(11f, Y(1), 30f), true, 0.7f);
        var pasilloP2 = NuevoFuego("Fuego_Pasillo_P2", new Vector3(11f, Y(2), 20f), true, 0.8f);
        var aulaP3 = NuevoFuego("Fuego_Aula_236-23_P2", CentroAmbiente(2, "236-23") + new Vector3(2f, 0f, 0f), true, 0.8f);
        var labRedes = NuevoFuego("Fuego_LabRedes_P3", CentroAmbiente(3, "Redes") + new Vector3(2f, 0f, -4f), false, 1.4f);
        foreach (var f in new[] { grande1, grande2, basurero, pasilloP2, aulaP3, labRedes }) f.transform.SetParent(g, true);

        Bounds b3 = LimitesAmbiente(3, "Cómputo 1");
        var humoLab3 = NuevoHumo("Humo_LabComputo1_P3", b3.min, b3.max, 10f);
        humoPasilloP3 = NuevoHumo("Humo_Pasillo_P3", new Vector3(10f, Y(3), 8f), new Vector3(14f, Y(3) + 3f, 40f), 7f);
        Bounds b2 = LimitesAmbiente(3, "Redes");
        var humoLabRedes = NuevoHumo("Humo_LabRedes_P3", b2.min, b2.max, 9f);
        humoPasilloP2 = NuevoHumo("Humo_Pasillo_P2", new Vector3(10f, Y(2), 6f), new Vector3(14f, Y(2) + 3f, 38f), 6f);
        var humoEscSur = NuevoHumo("Humo_EscaleraSur", new Vector3(14f, Y(1), 0f), new Vector3(24f, Y(3) + 3f, 10f), 5f);
        var humoPasilloP1 = NuevoHumo("Humo_Pasillo_P1", new Vector3(10f, Y(1), 4f), new Vector3(14f, Y(1) + 3f, 26f), 4f);
        foreach (var h in new[] { humoLab3, humoPasilloP3, humoLabRedes, humoPasilloP2, humoEscSur, humoPasilloP1 }) h.transform.SetParent(g, true);

        propagador = g.gameObject.AddComponent<PropagadorIncendio>();
        SetArray(propagador, "fuegosIniciales", new[] { grande1, basurero });
        SetArray(propagador, "humosIniciales", new[] { humoLab3 });
        var so = new SerializedObject(propagador);
        var etapas = so.FindProperty("etapas");
        var datos = new (string nombre, float t, Fuego[] f, ZonaHumo[] h)[]
        {
            ("Lab. de Cómputo 1 completo y pasillo del Piso 3", 20f, new[] { grande2 }, new[] { humoPasilloP3 }),
            ("Lab. de Redes (Piso 3) y pasillo del Piso 2", 40f, new[] { labRedes, pasilloP2 }, new[] { humoLabRedes }),
            ("Humo en el pasillo del Piso 2 y escalera sur", 60f, new Fuego[0], new[] { humoPasilloP2, humoEscSur }),
            ("Aula 236-23 (Piso 2) y pasillo del Piso 1", 85f, new[] { aulaP3 }, new[] { humoPasilloP1 }),
        };
        etapas.arraySize = datos.Length;
        for (int i = 0; i < datos.Length; i++)
        {
            var e = etapas.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("nombre").stringValue = datos[i].nombre;
            e.FindPropertyRelative("segundosDesdeEmergencia").floatValue = datos[i].t;
            var fs = e.FindPropertyRelative("fuegosNuevos"); fs.arraySize = datos[i].f.Length;
            for (int k = 0; k < datos[i].f.Length; k++) fs.GetArrayElementAtIndex(k).objectReferenceValue = datos[i].f[k];
            var hs = e.FindPropertyRelative("humosNuevos"); hs.arraySize = datos[i].h.Length;
            for (int k = 0; k < datos[i].h.Length; k++) hs.GetArrayElementAtIndex(k).objectReferenceValue = datos[i].h[k];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static BloqueoRuta CrearBloqueo(Transform salidaSur)
    {
        var go = new GameObject("BloqueoRuta_SalidaSur");
        go.transform.position = new Vector3(16.5f, Y(0), 1.6f);
        var obst = go.AddComponent<NavMeshObstacle>();
        obst.shape = NavMeshObstacleShape.Box;
        obst.center = new Vector3(0f, 1.5f, 0f);
        obst.size = new Vector3(5f, 3f, 3.6f);
        obst.carving = true;
        obst.carveOnlyStationary = false;
        var escombros = new GameObject("Escombros");
        escombros.transform.SetParent(go.transform, false);
        for (int i = 0; i < 7; i++)
        {
            var e = CajaCentro("Escombro", go.transform.position + new Vector3(Random.Range(-2f, 2f), 0.5f + i * 0.15f, Random.Range(-1.4f, 1.4f)), new Vector3(Random.Range(0.8f, 2f), Random.Range(0.4f, 1.2f), Random.Range(0.6f, 1.6f)), "Escombros", escombros.transform);
            e.transform.rotation = Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(0f, 180f), Random.Range(-25f, 25f));
        }
        Caja("Muro_Escombros", new Vector3(14.2f, Y(0), 0.2f), new Vector3(19f, Y(0) + 2.5f, 3.2f), "Escombros", escombros.transform).GetComponent<Renderer>().enabled = false;
        var fuego = NuevoFuego("Fuego_Bloqueo", go.transform.position + new Vector3(0f, 0f, 1.5f), false, 1.3f);
        fuego.transform.SetParent(go.transform, true);
        var b = go.AddComponent<BloqueoRuta>();
        SetArray(b, "objetosBloqueo", new[] { escombros });
        Set(b, "obstaculo", obst);
        SetArray(b, "fuegosBloqueo", new[] { fuego });
        Set(b, "salidaBloqueada", salidaSur);
        Set(b, "segundosTrasEmergencia", 35f);
        bloqueoActual = b;
        return b;
    }
    static BloqueoRuta bloqueoActual;

    // ------------------------------------------------------------------ misiones
    static void CrearMisiones(GameObject jugador)
    {
        var g = new GameObject("Misiones").transform;
        // Pulsador de alarma: Piso 1 junto a la escalera norte.
        var pulsador = CajaCentro("PulsadorAlarma_P1", new Vector3(10.15f, Y(1) + 1.3f, 58f), new Vector3(0.12f, 0.3f, 0.25f), "Rojo", g);
        Texto3D("ALARMA", new Vector3(10.25f, Y(1) + 1.6f, 58f), Quaternion.Euler(0f, -90f, 0f), 1.5f, Color.red, g);
        var p = pulsador.AddComponent<PulsadorAlarma>();
        Set(p, "boton", pulsador.GetComponent<Renderer>());

        // Puerta cortahumo en el acceso norte del Laboratorio de Cómputo 1 (Piso 3): cerrada evita que
        // el humo del laboratorio invada el pasillo del Piso 3. Abre hacia el laboratorio y no forma
        // parte del NavMesh, y el laboratorio tiene otra puerta, así que no bloquea la evacuación.
        var bisagra = new GameObject("PuertaCortahumo_LabComputo1_P3");
        bisagra.transform.SetParent(g, false);
        float zPuerta = 33f - 2f;
        bisagra.transform.position = new Vector3(10f, Y(3), zPuerta - AnchoPuerta / 2f);
        var hoja = CajaCentro("Hoja_Cortafuego", Vector3.zero, new Vector3(0.08f, 2.2f, AnchoPuerta), "Rojo", bisagra.transform);
        hoja.transform.localPosition = new Vector3(0f, 1.1f, AnchoPuerta / 2f);
        var pc = bisagra.AddComponent<PuertaCortahumo>();
        Set(pc, "hoja", bisagra.transform);
        Set(pc, "anguloAbierta", -95f);
        SetArray(pc, "zonasContenidas", new[] { humoPasilloP3 });

        // Verificador de aula: Piso 1, Aula 236-12.
        Bounds aula = LimitesAmbiente(1, "236-12");
        var zonaGO = new GameObject("Zona_Aula_236-12");
        zonaGO.transform.SetParent(g, false);
        zonaGO.transform.position = aula.center;
        var zonaCaja = zonaGO.AddComponent<BoxCollider>();
        zonaCaja.size = aula.size; zonaCaja.isTrigger = true;
        var panel = CajaCentro("Verificador_Aula_236-12", new Vector3(9.85f, Y(1) + 1.4f, aula.max.z + 0.2f - 3.4f), new Vector3(0.08f, 0.4f, 0.5f), "Naranja", g);
        var v = panel.AddComponent<VerificadorAula>();
        Set(v, "nombreAula", "Aula 236-12");
        Set(v, "zonaAula", zonaCaja);
        Set(v, "indicador", panel.GetComponent<Renderer>());

        // Extintor en el pasillo del Piso 1, cerca del inicio.
        var ext = new GameObject("Extintor");
        ext.transform.SetParent(g, false);
        ext.transform.position = new Vector3(13.6f, Y(1) + 0.6f, 45f);
        var cuerpo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cuerpo.name = "Cilindro"; cuerpo.transform.SetParent(ext.transform, false);
        cuerpo.transform.localScale = new Vector3(0.18f, 0.3f, 0.18f);
        cuerpo.GetComponent<Renderer>().sharedMaterial = mats["Rojo"];
        var boquilla = CajaCentro("Boquilla", Vector3.zero, new Vector3(0.05f, 0.05f, 0.25f), "Monitor", ext.transform, false);
        boquilla.transform.localPosition = new Vector3(0f, 0.3f, 0.15f);
        var chorro = new GameObject("Chorro").AddComponent<ParticleSystem>();
        chorro.transform.SetParent(ext.transform, false);
        chorro.transform.localPosition = new Vector3(0f, 0.3f, 0.3f);
        ConfigurarParticulas(chorro, new Color(0.95f, 0.95f, 1f, 0.8f), 0.3f, 120f, 9f, 0.5f, false);
        var e = ext.AddComponent<Extintor>();
        Set(e, "chorro", chorro);
        Set(e, "accionUsar", Accion("Attack"));
        Texto3D("EXTINTOR", new Vector3(13.85f, Y(1) + 1.6f, 45f), Quaternion.Euler(0f, 90f, 0f), 1.5f, Color.red, g);
    }

    // ------------------------------------------------------------------ personas
    static GameObject NuevaPersona(string nombre, Vector3 pos, int color, out Transform cuerpo)
    {
        var go = new GameObject(nombre);
        go.transform.position = pos;
        var ag = go.AddComponent<NavMeshAgent>();
        ag.radius = 0.3f; ag.height = 1.8f; ag.acceleration = 10f; ag.angularSpeed = 360f; ag.stoppingDistance = 0.3f;
        var c = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        c.name = "Cuerpo";
        c.transform.SetParent(go.transform, false);
        c.transform.localPosition = new Vector3(0f, 0.75f, 0f);
        c.transform.localScale = new Vector3(0.5f, 0.75f, 0.35f);
        c.GetComponent<Renderer>().sharedMaterial = mats["Camisa" + (color % 6)];
        var cabeza = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        cabeza.name = "Cabeza";
        cabeza.transform.SetParent(c.transform, false);
        cabeza.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        cabeza.transform.localScale = new Vector3(0.6f, 0.4f, 0.85f);
        cabeza.GetComponent<Renderer>().sharedMaterial = mats["Piel"];
        Object.DestroyImmediate(cabeza.GetComponent<Collider>());
        cuerpo = c.transform;
        return go;
    }

    static GameObject Indicador(Transform padre)
    {
        var i = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        i.name = "Indicador_Ayuda";
        i.transform.SetParent(padre, false);
        i.transform.localPosition = new Vector3(0f, 2.3f, 0f);
        i.transform.localScale = Vector3.one * 0.3f;
        i.GetComponent<Renderer>().sharedMaterial = mats["Ayuda"];
        Object.DestroyImmediate(i.GetComponent<Collider>());
        return i;
    }

    static void CrearNPCs(Transform encuentro, Transform[] salidas)
    {
        var g = new GameObject("Personas").transform;
        var rnd = new System.Random(236);
        int n = 0;
        for (int piso = 0; piso < 4; piso++)
        {
            var amb = Distribucion(piso).Where(a => a.tipo != "banos").ToList();
            var puntos = new List<Transform>();
            var pg = new GameObject("Patrulla_" + NombrePiso[piso]).transform;
            pg.SetParent(g, false);
            foreach (var a in amb) puntos.Add(Punto("P_" + a.nombre, new Vector3(a.oeste ? (a.tipo == "aula" ? 9f : 6f) : (a.tipo == "aula" ? 15f : 18f), Y(piso), a.z1 - 2f), pg));
            for (float z = 6f; z < 64f; z += 14f) puntos.Add(Punto("P_Pasillo", new Vector3(12f, Y(piso), z), pg));

            for (int i = 0; i < 6; i++)
            {
                var a = amb[(i * 2 + piso) % amb.Count];
                Vector3 pos = new Vector3(a.oeste ? 8.8f : 15.2f, Y(piso) + 0.05f, Mathf.Lerp(a.z0 + 1f, a.z1 - 1f, (float)rnd.NextDouble()));
                if (i >= 4) pos = new Vector3(11.5f + (float)rnd.NextDouble(), Y(piso) + 0.05f, 6f + (float)rnd.NextDouble() * 54f);
                var go = NuevaPersona("Persona_" + NombrePiso[piso] + "_" + (i + 1), pos, n, out Transform cuerpo);
                go.transform.SetParent(g, true);
                var pe = go.AddComponent<PersonaEvacuando>();
                bool desorientada = (piso == 2 && i == 1) || (piso == 3 && i == 4);
                Set(pe, "puntoEncuentro", encuentro);
                Set(pe, "cuerpo", cuerpo);
                var mios = new List<Transform> { puntos[(i * 2 + piso) % amb.Count], puntos[amb.Count + (i % (puntos.Count - amb.Count))], puntos[(i * 2 + piso + 3) % amb.Count] };
                SetArray(pe, "puntosPatrulla", mios);
                SetArray(pe, "salidas", salidas);
                Set(pe, "salidaPreferida", n % 3);
                Set(pe, "velocidadEvacuacion", 3.2f + (float)rnd.NextDouble() * 2.0f);
                Set(pe, "esDesorientada", desorientada);
                if (desorientada)
                {
                    go.name += "_Desorientada";
                    Set(pe, "indicadorAyuda", Indicador(go.transform));
                }
                n++;
            }
        }
    }

    static void CrearAtrapados(Transform encuentro)
    {
        var g = new GameObject("PersonasAtrapadas").transform;
        // Posiciones en zonas libres del NavMesh (pasillos entre mesas, fondo del aula, centro del baño).
        var datos = new (string id, Vector3 pos, string nombre)[]
        {
            ("Banos_Piso1", new Vector3(5.5f, Y(1), 5.5f), "Ana (tobillo lesionado en el baño del Piso 1)"),
            ("Aula_236-27", new Vector3(21.5f, Y(2), 32.2f), "Luis (atrapado bajo un estante, Aula 236-27)"),
            ("LabComputo1_Piso3", new Vector3(3.7f, Y(3), 25f), "Docente Rosa (intoxicada por humo, Lab. de Cómputo 1)"),
        };
        int i = 0;
        foreach (var d in datos)
        {
            var go = NuevaPersona("Atrapada_" + d.id, d.pos + new Vector3(0f, 0.05f, 0f), 3 + i, out Transform cuerpo);
            go.transform.SetParent(g, true);
            cuerpo.GetComponent<Renderer>().sharedMaterial = mats["Naranja"];
            var pa = go.AddComponent<PersonaAtrapada>();
            Set(pa, "nombrePersona", d.nombre);
            Set(pa, "cuerpo", cuerpo);
            Set(pa, "indicadorAyuda", Indicador(go.transform));
            Set(pa, "puntoEncuentro", encuentro);
            i++;
        }
    }

    // ------------------------------------------------------------------ iluminación de emergencia
    static void CrearIluminacionEmergencia()
    {
        var go = new GameObject("IluminacionEmergencia");
        var alarma = go.AddComponent<LucesAlarma>();
        SetArray(alarma, "luces", lucesAlarma);
        Set(alarma, "sol", RenderSettings.sun);
        var sirena = go.AddComponent<AudioSource>();
        sirena.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Alarma.wav");
        sirena.loop = true; sirena.playOnAwake = false; sirena.spatialBlend = 0f; sirena.volume = 0.35f;
        var c = go.AddComponent<ControladorIluminacionEmergencia>();
        SetArray(c, "lucesNormales", lucesNormales);
        SetArray(c, "lamparasNormales", lamparas);
        Set(c, "materialLamparaApagada", mats["LamparaApagada"]);
        SetArray(c, "lucesEmergencia", lucesEmergencia);
        Set(c, "lucesAlarma", alarma);
        SetArray(c, "sirenas", new[] { sirena });
        SetArray(c, "senales", senales);
        if (bloqueoActual != null) SetArray(bloqueoActual, "senalesAfectadas", senalesSur);
    }

    // ------------------------------------------------------------------ HUD y resultados
    static RectTransform UI(string nombre, Transform padre, Vector2 anclaMin, Vector2 anclaMax, Vector2 pos, Vector2 tam)
    {
        var go = new GameObject(nombre, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(padre, false);
        rt.anchorMin = anclaMin; rt.anchorMax = anclaMax; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = tam;
        return rt;
    }

    static Image Imagen(string nombre, Transform padre, Color color, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 tam)
    {
        var img = UI(nombre, padre, aMin, aMax, pos, tam).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static TextMeshProUGUI TextoUI(string nombre, Transform padre, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 tam, float tamFuente, TextAlignmentOptions alin)
    {
        var t = UI(nombre, padre, aMin, aMax, pos, tam).gameObject.AddComponent<TextMeshProUGUI>();
        t.fontSize = tamFuente;
        t.alignment = alin;
        t.color = Color.white;
        t.raycastTarget = false;
        t.richText = true;
        return t;
    }

    static void CrearHUD(GameObject jugador)
    {
        var canvasGO = new GameObject("Canvas_HUD");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();
        Transform c = canvasGO.transform;
        Vector2 full0 = Vector2.zero, full1 = Vector2.one;

        var humo = Imagen("Pantalla_Humo", c, new Color(0.35f, 0.35f, 0.35f, 0f), full0, full1, Vector2.zero, Vector2.zero);
        var roja = Imagen("Pantalla_Roja", c, new Color(0.8f, 0f, 0f, 0f), full0, full1, Vector2.zero, Vector2.zero);
        Imagen("Mira", c, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));

        // Barra de vida (Slider).
        var sliderGO = DefaultControls.CreateSlider(new DefaultControls.Resources());
        sliderGO.name = "Barra_Vida";
        var srt = sliderGO.GetComponent<RectTransform>();
        srt.SetParent(c, false);
        srt.anchorMin = srt.anchorMax = new Vector2(0f, 0f);
        srt.anchoredPosition = new Vector2(200f, 40f);
        srt.sizeDelta = new Vector2(320f, 24f);
        var slider = sliderGO.GetComponent<Slider>();
        slider.interactable = false;
        if (slider.handleRect != null) slider.handleRect.gameObject.SetActive(false);
        if (slider.fillRect != null) slider.fillRect.GetComponent<Image>().color = new Color(0.85f, 0.15f, 0.15f);
        TextoUI("Etiqueta_Vida", c, Vector2.zero, Vector2.zero, new Vector2(200f, 68f), new Vector2(320f, 30f), 22f, TextAlignmentOptions.Left).text = "VIDA";

        var misiones = TextoUI("Texto_Misiones", c, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(260f, -180f), new Vector2(500f, 340f), 22f, TextAlignmentOptions.TopLeft);
        var tiempo = TextoUI("Texto_Tiempo", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(900f, 50f), 32f, TextAlignmentOptions.Center);
        var estado = TextoUI("Texto_Estado", c, Vector2.zero, Vector2.zero, new Vector2(300f, 130f), new Vector2(520f, 80f), 22f, TextAlignmentOptions.BottomLeft);
        var indicacion = TextoUI("Texto_Indicacion", c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(900f, 50f), 30f, TextAlignmentOptions.Center);
        indicacion.color = new Color(1f, 0.92f, 0.3f);
        var aviso = TextoUI("Texto_Aviso", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1300f, 90f), 28f, TextAlignmentOptions.Center);

        var banner = Imagen("Banner_Emergencia", c, new Color(0.8f, 0f, 0f, 0.55f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(700f, 44f));
        TextoUI("Texto_Banner", banner.transform, full0, full1, Vector2.zero, Vector2.zero, 28f, TextAlignmentOptions.Center).text = "¡EMERGENCIA! EVACÚA AL PATIO";

        var hud = canvasGO.AddComponent<HudSimulacro>();
        Set(hud, "textoMisiones", misiones);
        Set(hud, "textoTiempo", tiempo);
        Set(hud, "textoEstado", estado);
        Set(hud, "textoIndicacion", indicacion);
        Set(hud, "textoAviso", aviso);
        Set(hud, "bannerEmergencia", banner.gameObject);
        Set(hud, "interaccion", jugador.GetComponent<InteraccionJugador>());
        Set(hud, "controlador", jugador.GetComponent<ControladorPrimeraPersona>());
        Set(hud, "salud", jugador.GetComponent<SaludJugador>());

        var salud = jugador.GetComponent<SaludJugador>();
        Set(salud, "barraVida", slider);
        Set(salud, "pantallaRoja", roja);
        Set(salud, "pantallaHumo", humo);

        // Pantalla de resultados.
        var panel = Imagen("Panel_Resultados", c, new Color(0f, 0f, 0f, 0.85f), full0, full1, Vector2.zero, Vector2.zero);
        panel.raycastTarget = true;
        var titulo = TextoUI("Titulo_Resultado", panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1000f, 120f), 90f, TextAlignmentOptions.Center);
        var detalle = TextoUI("Detalle_Resultado", panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1100f, 440f), 28f, TextAlignmentOptions.Top);
        var botonGO = TMP_DefaultControls.CreateButton(new TMP_DefaultControls.Resources());
        botonGO.name = "Boton_Reiniciar";
        var brt = botonGO.GetComponent<RectTransform>();
        brt.SetParent(panel.transform, false);
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.anchoredPosition = new Vector2(0f, -300f);
        brt.sizeDelta = new Vector2(320f, 70f);
        var btxt = botonGO.GetComponentInChildren<TMP_Text>();
        btxt.text = "REINICIAR (R)"; btxt.fontSize = 32f; btxt.color = Color.black;
        var pr = canvasGO.AddComponent<PantallaResultados>();
        Set(pr, "panel", panel.gameObject);
        Set(pr, "titulo", titulo);
        Set(pr, "detalle", detalle);
        Set(pr, "botonReiniciar", botonGO.GetComponent<Button>());
        SetArray(pr, "desactivarAlTerminar", new Behaviour[] { jugador.GetComponent<ControladorPrimeraPersona>(), jugador.GetComponent<InteraccionJugador>() });

        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        var modulo = es.AddComponent<InputSystemUIInputModule>();
        modulo.AssignDefaultActions();
    }
}
#endif
