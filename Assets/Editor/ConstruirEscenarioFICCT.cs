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

// Construye automáticamente el escenario completo del Módulo 236 de la FICCT (UAGRM, Santa Cruz, Bolivia):
// bloque rectangular de 5 niveles (PB + 4 pisos, 24 x 66 m) con azotea plana y retícula de hormigón blanco.
// Frente = lado corto (Z = 0): canaleta con puentecito, pórtico de doble altura con banderas, balcón en el Piso 1.
// Parqueo a la izquierda y cancha de fútbol (punto de encuentro) a la derecha. Hall con gradas y ascensor,
// pasillo largo con aulas y baños al fondo, auditorio y laboratorios iMac en el Piso 4.
// Menú: FICCT > Construir Escenario Completo.
// Consola: Unity -batchmode -quit -projectPath . -executeMethod ConstruirEscenarioFICCT.ConstruirYGuardarBatch
public static class ConstruirEscenarioFICCT
{
    const string RutaEscena = "Assets/Scenes/Escenario.unity";
    const string RutaNavMesh = "Assets/Scenes/Escenario/NavMesh-Navegacion.asset";
    const string CarpetaMateriales = "Assets/Materiales/Generados";
    const float AlturaPiso = 3.3f;
    const float BaseY = 0.35f;      // el piso de planta baja queda 35 cm sobre el suelo del campus
    const float Muro = 0.2f;
    const float AltoMuro = 3.1f;    // de piso a losa
    const float AnchoPuerta = 1.6f;
    const float Ancho = 24f, Largo = 66f;
    const int Pisos = 5;
    // Franjas: frontal Z 0-12, hall de gradas/ascensor Z 12-24, pasillo de aulas Z 24-66 (aulas oeste X 0-10, pasillo X 10-14, aulas este X 14-24).

    static readonly string[] NombrePiso = { "Planta Baja", "Piso 1", "Piso 2", "Piso 3", "Piso 4" };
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
        for (int p = 0; p < Pisos; p++) ConstruirPiso(p);
        Escalera();
        Ascensor();
        FachadaExterior();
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
        Transform salidaFrontal = Punto("Salida_Frontal_Principal", new Vector3(12f, 0f, -10f));
        Transform salidaEste = Punto("Salida_Este_Emergencia_Cancha", new Vector3(28f, 0f, 34f));
        Transform salidaTrasera = Punto("Salida_Trasera", new Vector3(12f, 0f, 70f));
        Transform[] salidas = { salidaFrontal, salidaEste, salidaTrasera };

        GameObject jugador = CrearJugador(new Vector3(12f, Y(1) + 0.05f, 40f), out Camera camara);
        var bloqueo = CrearBloqueo(salidaTrasera);
        CrearIncendio();
        CrearMisiones(jugador);
        CrearNPCs(puntoEncuentro, salidas);
        CrearAtrapados(puntoEncuentro);
        CrearIluminacionEmergencia();
        CrearHUD(jugador, camara, puntoEncuentro);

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
        Mat("Vidrio", new Color(0.3f, 0.4f, 0.48f), 0.95f);
        HacerTransparente(Mat("VidrioClaro", new Color(0.72f, 0.85f, 0.92f), 0.95f), 0.22f);
        // Exterior, fachada e identidad FICCT (azul marino, blanco y rojo).
        Mat("Beige", new Color(0.86f, 0.78f, 0.62f));
        Mat("ColumnaGris", new Color(0.55f, 0.55f, 0.56f));
        Mat("VerdeBandera", new Color(0.0f, 0.55f, 0.22f));
        Mat("Amarillo", new Color(0.98f, 0.82f, 0.08f));
        Mat("Seto", new Color(0.12f, 0.42f, 0.14f));
        Mat("Ladrillo", new Color(0.62f, 0.33f, 0.25f));
        Mat("Asfalto", new Color(0.18f, 0.18f, 0.19f));
        Mat("Agua", new Color(0.25f, 0.35f, 0.38f), 0.9f);
        Mat("Tronco", new Color(0.45f, 0.33f, 0.2f));
        Mat("Hoja", new Color(0.15f, 0.5f, 0.15f));
        Mat("PanoRojo", new Color(0.75f, 0.1f, 0.12f));
        Mat("AzulMarino", new Color(0.05f, 0.1f, 0.3f));
        Mat("PanelCafe", new Color(0.42f, 0.26f, 0.13f));
        // Aulas, laboratorios iMac, ascensor y auditorio.
        Mat("MesaBlanca", new Color(0.95f, 0.95f, 0.95f));
        Mat("MaderaCafe", new Color(0.48f, 0.3f, 0.16f), 0.35f);
        Mat("MesaClara", new Color(0.9f, 0.88f, 0.82f));
        Mat("Plata", new Color(0.8f, 0.81f, 0.83f), 0.8f);
        Mat("PantallaMac", new Color(0.02f, 0.02f, 0.03f), 0.95f);
        Mat("TecladoBlanco", new Color(0.97f, 0.97f, 0.97f), 0.5f);
        Mat("AceroInox", new Color(0.72f, 0.73f, 0.75f), 0.85f);
        Mat("Parquet", new Color(0.66f, 0.42f, 0.22f), 0.45f);
        Mat("ParquetOscuro", new Color(0.55f, 0.34f, 0.17f), 0.45f);
        Mat("Telon", new Color(0.65f, 0.05f, 0.07f));
        Mat("MantelAzul", new Color(0.05f, 0.1f, 0.32f));
        Mat("PlasticoBlanco", new Color(0.96f, 0.96f, 0.95f), 0.5f);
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
        // Personajes caricatura: poleras de colores vivos, tonos de piel cálidos y cara.
        Color[] poleras = {
            new Color(0.9f, 0.15f, 0.15f), new Color(0.15f, 0.4f, 0.9f), new Color(0.15f, 0.7f, 0.3f), new Color(1f, 0.85f, 0.1f),
            new Color(1f, 0.5f, 0.05f), new Color(0.55f, 0.25f, 0.8f), new Color(0.4f, 0.8f, 1f), new Color(0.1f, 0.75f, 0.7f),
            new Color(1f, 0.45f, 0.7f), new Color(0.6f, 0.95f, 0.2f), new Color(1f, 0.5f, 0.42f), new Color(0.95f, 0.95f, 0.95f) };
        for (int i = 0; i < poleras.Length; i++) Mat("Polera" + i, poleras[i], 0.3f);
        Color[] pieles = { new Color(0.96f, 0.78f, 0.62f), new Color(0.85f, 0.64f, 0.46f), new Color(0.7f, 0.5f, 0.34f), new Color(0.5f, 0.34f, 0.22f) };
        for (int i = 0; i < pieles.Length; i++) Mat("PielToon" + i, pieles[i], 0.35f);
        Color[] pantalones = { new Color(0.12f, 0.2f, 0.4f), new Color(0.15f, 0.15f, 0.17f), new Color(0.3f, 0.42f, 0.62f) };
        for (int i = 0; i < pantalones.Length; i++) Mat("Pantalon" + i, pantalones[i]);
        Mat("Ojo", new Color(0.05f, 0.04f, 0.04f), 0.9f);
        Mat("Boca", new Color(0.35f, 0.08f, 0.08f), 0.4f);
        Mat("Ceja", new Color(0.18f, 0.11f, 0.06f));
        Mat("Mejilla", new Color(1f, 0.55f, 0.55f));
        Mat("Zapato", new Color(0.95f, 0.95f, 0.95f), 0.5f);
        // Tipos de personaje: docentes (camisa + corbata + pantalón formal), auxiliares (credencial),
        // limpieza (overol amarillo) y el Decano Miguel Peinado (camisa gris-celeste a cuadritos y Rolex).
        Color[] camisasDoc = { new Color(0.97f, 0.97f, 0.97f), new Color(0.68f, 0.84f, 0.96f), new Color(0.96f, 0.92f, 0.8f), new Color(0.82f, 0.76f, 0.93f) };
        for (int i = 0; i < camisasDoc.Length; i++) Mat("CamisaDocente" + i, camisasDoc[i], 0.3f);
        Color[] corbatas = { new Color(0.8f, 0.08f, 0.1f), new Color(0.06f, 0.1f, 0.35f), new Color(0.45f, 0.05f, 0.12f), new Color(0.05f, 0.35f, 0.15f) };
        for (int i = 0; i < corbatas.Length; i++) Mat("Corbata" + i, corbatas[i], 0.45f);
        Color[] formales = { new Color(0.06f, 0.06f, 0.07f), new Color(0.24f, 0.25f, 0.27f), new Color(0.07f, 0.11f, 0.28f), new Color(0.33f, 0.22f, 0.12f) };
        for (int i = 0; i < formales.Length; i++) Mat("PantalonFormal" + i, formales[i], 0.25f);
        Mat("ZapatoNegro", new Color(0.05f, 0.04f, 0.04f), 0.75f);
        Mat("Cabello", new Color(0.06f, 0.05f, 0.05f), 0.35f);
        Mat("CabelloCafe", new Color(0.25f, 0.15f, 0.08f), 0.3f);
        Mat("Lanyard0", new Color(0.1f, 0.3f, 0.85f), 0.3f);
        Mat("Lanyard1", new Color(0.85f, 0.1f, 0.12f), 0.3f);
        Mat("Credencial", new Color(0.98f, 0.98f, 0.98f), 0.6f);
        Mat("CredencialAzul", new Color(0.05f, 0.3f, 0.8f), 0.5f);
        Mat("OverolAmarillo", new Color(0.95f, 0.78f, 0.08f), 0.3f);
        Mat("OverolAmarilloOscuro", new Color(0.8f, 0.6f, 0.04f), 0.3f);
        Mat("Cinturon", new Color(0.12f, 0.1f, 0.08f), 0.5f);
        Mat("PielDecano", new Color(0.76f, 0.56f, 0.42f), 0.35f);
        var camisaDecano = Mat("CamisaDecano", new Color(0.84f, 0.87f, 0.90f), 0.3f);
        camisaDecano.SetTexture("_BaseMap", TexturaCuadritos());
        camisaDecano.mainTexture = camisaDecano.GetTexture("_BaseMap");
        camisaDecano.SetTextureScale("_BaseMap", new Vector2(5f, 5f));
        Mat("CamisaDecanoBolsillo", new Color(0.78f, 0.82f, 0.86f), 0.3f);
        Mat("CuelloBlanco", Color.white, 0.4f);
        Mat("BotonOscuro", new Color(0.12f, 0.12f, 0.14f), 0.7f);
        Mat("PantalonDecano", new Color(0.07f, 0.09f, 0.16f), 0.25f);
        Mat("CejaNegra", new Color(0.03f, 0.03f, 0.03f));
        Mat("RolexOro", new Color(0.9f, 0.72f, 0.28f), 0.85f, null, 0.9f);
        Mat("RolexAcero", new Color(0.82f, 0.83f, 0.85f), 0.85f, null, 0.9f);
        Mat("RolexEsfera", new Color(0.02f, 0.5f, 0.28f), 0.9f, new Color(0.0f, 0.18f, 0.09f), 0.6f);
        Mat("CartelDorado", new Color(0.12f, 0.09f, 0.02f), 0.5f);
        Mat("CartelOscuro", new Color(0.06f, 0.07f, 0.1f), 0.4f);
        Mat("MaderaDecano", new Color(0.24f, 0.13f, 0.06f), 0.55f);
        Mat("CueroNegro", new Color(0.05f, 0.05f, 0.06f), 0.6f);
        Mat("Alfombra", new Color(0.35f, 0.08f, 0.1f), 0.1f);
        Mat("Libros0", new Color(0.6f, 0.1f, 0.1f)); Mat("Libros1", new Color(0.1f, 0.25f, 0.55f)); Mat("Libros2", new Color(0.15f, 0.45f, 0.2f));
    }

    // Textura de cuadritos finos para la camisa del Decano (se guarda como asset para que la escena la conserve).
    static Texture2D TexturaCuadritos()
    {
        string ruta = CarpetaMateriales + "/T_CamisaCuadritos.asset";
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        if (t != null) return t;
        t = new Texture2D(32, 32, TextureFormat.RGBA32, true) { name = "T_CamisaCuadritos", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                bool linea = x % 8 == 0 || y % 8 == 0;
                bool fina = x % 8 == 4 || y % 8 == 4;
                float v = linea ? 0.8f : fina ? 0.9f : 1f;
                t.SetPixel(x, y, new Color(v, v, v * 1.0f, 1f));
            }
        t.Apply(true);
        AssetDatabase.CreateAsset(t, ruta);
        return t;
    }

    static Material Mat(string nombre, Color color, float suavidad = 0.2f, Color? emision = null, float metalico = 0f)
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
        m.SetFloat("_Metallic", metalico);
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

    // Vidrio transparente URP (deja pasar la luz del día y no proyecta sombra).
    static Material HacerTransparente(Material m, float alfa)
    {
        Color c = m.GetColor("_BaseColor"); c.a = alfa;
        m.SetColor("_BaseColor", c); m.color = c;
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) { m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha); }
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetShaderPassEnabled("ShadowCaster", false);
        EditorUtility.SetDirty(m);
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
        sol.intensity = 1.8f;
        sol.color = new Color(1f, 0.97f, 0.9f);
        sol.shadows = LightShadows.Soft;
        sol.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
        RenderSettings.sun = sol;
        RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        // Luz ambiente tricolor (no depende de hornear iluminación): interiores luminosos de día.
        // LucesAlarma la atenúa cuando suena la alarma (apagón con luces de emergencia).
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.80f, 0.84f, 0.90f);
        RenderSettings.ambientEquatorColor = new Color(0.70f, 0.70f, 0.68f);
        RenderSettings.ambientGroundColor = new Color(0.48f, 0.46f, 0.42f);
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

    static GameObject Rampa(string nombre, Vector3 abajo, Vector3 arriba, float ancho, string mat, Transform g)
    {
        Vector3 dir = arriba - abajo;
        Quaternion rot = Quaternion.LookRotation(dir.normalized);
        var r = GameObject.CreatePrimitive(PrimitiveType.Cube);
        r.name = nombre;
        r.transform.SetParent(g, false);
        r.transform.rotation = rot;
        r.transform.position = (abajo + arriba) / 2f - rot * Vector3.up * 0.1f;
        r.transform.localScale = new Vector3(ancho, 0.2f, dir.magnitude + 0.2f);
        r.GetComponent<Renderer>().sharedMaterial = mats[mat];
        return r;
    }

    // Frente del módulo = lado corto (Z = 0). Mirando el frente: parqueo a la izquierda (X < 0)
    // y cancha de fútbol / punto de encuentro a la derecha (X > 24).
    static void Exterior()
    {
        Transform g = Grupo("Exterior");
        // Suelo del campus con la canaleta frontal recortada (Z -4.6 a -3.2).
        Caja("Suelo_Campus", new Vector3(-60f, -0.5f, -35f), new Vector3(90f, 0f, -4.6f), "Concreto", g);
        Caja("Suelo_Campus", new Vector3(-60f, -0.5f, -3.2f), new Vector3(90f, 0f, 95f), "Concreto", g);
        Caja("Suelo_Campus", new Vector3(-60f, -0.5f, -4.6f), new Vector3(-14f, 0f, -3.2f), "Concreto", g);
        Caja("Suelo_Campus", new Vector3(38f, -0.5f, -4.6f), new Vector3(90f, 0f, -3.2f), "Concreto", g);
        Caja("Canaleta_Fondo", new Vector3(-14f, -0.5f, -4.6f), new Vector3(38f, -0.3f, -3.2f), "Agua", g);
        float alto = 14f;
        foreach (var (min, max) in new[] {
            (new Vector3(-61f, 0f, -36f), new Vector3(-60f, alto, 96f)), (new Vector3(90f, 0f, -36f), new Vector3(91f, alto, 96f)),
            (new Vector3(-61f, 0f, -36f), new Vector3(91f, alto, -35f)), (new Vector3(-61f, 0f, 95f), new Vector3(91f, alto, 96f)) })
        {
            var l = Caja("Limite_Mapa", min, max, "Concreto", g);
            Object.DestroyImmediate(l.GetComponent<MeshRenderer>());
        }
        Caja("Avenida", new Vector3(-60f, 0f, -24f), new Vector3(90f, 0.01f, -15f), "Asfalto", g, false);
        Caja("Vereda_Frontal", new Vector3(-60f, 0f, -15f), new Vector3(90f, 0.015f, -12f), "PisoPasillo", g, false);
        Caja("Cesped_Frontal", new Vector3(-14f, 0f, -12f), new Vector3(38f, 0.01f, -4.6f), "Cesped", g, false);
        Caja("Cesped_Oeste", new Vector3(-48f, 0f, -12f), new Vector3(-33f, 0.02f, 75f), "Cesped", g, false);
        Caja("Cesped_Trasero", new Vector3(-33f, 0f, 70f), new Vector3(70f, 0.02f, 90f), "Cesped", g, false);

        // Puentecito sobre la canaleta: rampa beige a la izquierda y 2 escalones a la derecha.
        Transform acceso = Grupo("Acceso_Frontal", g);
        Caja("Puentecito_Losa", new Vector3(9f, 0.15f, -4.9f), new Vector3(15f, BaseY, -2.9f), "Beige", acceso);
        Rampa("Rampa_Beige_Izquierda", new Vector3(10.5f, 0f, -8.6f), new Vector3(10.5f, BaseY, -4.9f), 3f, "Beige", acceso);
        Caja("Escalon_1", new Vector3(12f, 0f, -6.4f), new Vector3(15f, 0.12f, -4.9f), "Beige", acceso);
        Caja("Escalon_2", new Vector3(12f, 0f, -5.65f), new Vector3(15f, 0.24f, -4.9f), "Beige", acceso);
        foreach (float x in new[] { 9.05f, 14.95f }) Tubo("Baranda_Puente", new Vector3(x, BaseY + 0.9f, -4.9f), new Vector3(x, BaseY + 0.9f, -2.9f), 0.05f, "Barandal", acceso);
        // Pórtico de doble altura con 2 columnas grises y las banderas entre ellas.
        Caja("Atrio_Portico", new Vector3(6f, 0f, -2.9f), new Vector3(18f, BaseY, 0f), "Beige", acceso);
        Caja("Columna_Portico_Izq", new Vector3(7.3f, BaseY, -2.9f), new Vector3(8.3f, Y(2), -2.1f), "ColumnaGris", acceso);
        Caja("Columna_Portico_Der", new Vector3(15.7f, BaseY, -2.9f), new Vector3(16.7f, Y(2), -2.1f), "ColumnaGris", acceso);
        Caja("Losa_Portico", new Vector3(6.8f, Y(2) - 0.35f, -3.1f), new Vector3(17.2f, Y(2), 0f), "Fachada", acceso, false);
        Bandera(acceso, "Bandera_SantaCruz", new Vector3(10.6f, BaseY, -2.5f), new[] { "VerdeBandera", "Linea", "VerdeBandera" });
        Bandera(acceso, "Bandera_Bolivia", new Vector3(13.0f, BaseY, -2.5f), new[] { "Rojo", "Amarillo", "VerdeBandera" });
        // Setos verdes frondosos flanqueando el acceso.
        CajaCentro("Seto_Acceso_Izq", new Vector3(5.9f, 0.55f, -6.5f), new Vector3(5.6f, 1.1f, 1.8f), "Seto", acceso);
        CajaCentro("Seto_Acceso_Der", new Vector3(18.1f, 0.55f, -6.5f), new Vector3(5.6f, 1.1f, 1.8f), "Seto", acceso);
        CajaCentro("Seto_Fachada_Izq", new Vector3(3.1f, 0.5f, -1.7f), new Vector3(5.2f, 1f, 1.6f), "Seto", acceso);
        CajaCentro("Seto_Fachada_Der", new Vector3(20.9f, 0.5f, -1.7f), new Vector3(5.2f, 1f, 1.6f), "Seto", acceso);
        // Plataformas de las salidas lateral (emergencia, hacia la cancha) y trasera.
        Caja("Plataforma_Salida_Emergencia", new Vector3(24f, 0f, 32f), new Vector3(25.4f, BaseY, 36f), "Concreto", g);
        Caja("Plataforma_Salida_Trasera", new Vector3(9.6f, 0f, 66f), new Vector3(14.4f, BaseY, 67.4f), "Concreto", g);

        // Izquierda: parqueo de ladrillo rojizo, vereda, pasillo techado, bolardos y palmeras.
        Transform pq = Grupo("Parqueo_Izquierdo", g);
        Caja("Parqueo_Ladrillo", new Vector3(-32f, 0f, -2f), new Vector3(-6.5f, 0.02f, 62f), "Ladrillo", pq, false);
        for (float z = 0f; z <= 60f; z += 3f)
        {
            Caja("Linea_Parqueo", new Vector3(-31.5f, 0.02f, z - 0.05f), new Vector3(-26f, 0.03f, z + 0.05f), "Linea", pq, false);
            Caja("Linea_Parqueo", new Vector3(-12.5f, 0.02f, z - 0.05f), new Vector3(-7f, 0.03f, z + 0.05f), "Linea", pq, false);
        }
        int ca = 0;
        foreach (float z in new[] { 1.5f, 7.5f, 10.5f, 19.5f, 28.5f, 37.5f, 46.5f, 52.5f })
        {
            Auto(pq, new Vector3(-28.7f, 0f, z), ca++);
            if (ca % 2 == 0) Auto(pq, new Vector3(-9.8f, 0f, z + 3f), ca + 3);
        }
        Caja("Vereda_Lateral", new Vector3(-6.5f, 0f, -2f), new Vector3(-0.6f, 0.03f, 66f), "PisoPasillo", pq, false);
        Transform pt = Grupo("Pasillo_Techado", pq);
        for (float z = -1f; z <= 61f; z += 5f)
            foreach (float x in new[] { -5.4f, -1.6f })
                Tubo("Poste_Metalico", new Vector3(x, 0f, z), new Vector3(x, 2.7f, z), 0.1f, "Barandal", pt);
        foreach (float s in new[] { -1f, 1f })
        {
            var t = CajaCentro("Techo_DosAguas", new Vector3(-3.5f + s * 1.0f, 3.05f, 30f), new Vector3(2.3f, 0.05f, 63f), "Aluminio", pt, false);
            t.transform.rotation = Quaternion.Euler(0f, 0f, s * -18f);
        }
        for (float z = 0f; z <= 60f; z += 3f)
            CajaCentro("Bolardo_Amarillo", new Vector3(-6.8f, 0.4f, z), new Vector3(0.2f, 0.8f, 0.2f), "Amarillo", pq, false);
        for (float z = -6f; z <= 66f; z += 12f) Palmera(g, new Vector3(-38f, 0f, z));
        foreach (var v in new[] { new Vector3(-9f, 0f, -8f), new Vector3(-2f, 0f, -9f), new Vector3(27f, 0f, -8.5f), new Vector3(34f, 0f, -9f), new Vector3(28f, 0f, 70f), new Vector3(-4f, 0f, 72f) })
            Palmera(g, v);
    }

    static void Bandera(Transform g, string nombre, Vector3 basePos, string[] franjas)
    {
        Transform b = Grupo(nombre, g);
        Tubo("Asta", basePos, basePos + Vector3.up * 5.4f, 0.07f, "Metal", b);
        for (int i = 0; i < franjas.Length; i++)
            CajaCentro("Franja_" + franjas[i], basePos + new Vector3(0.75f, 5.25f - 0.14f - i * 0.28f, 0f), new Vector3(1.4f, 0.28f, 0.02f), franjas[i], b, false);
    }

    static void Palmera(Transform g, Vector3 p)
    {
        Transform t = Grupo("Palmera", g);
        Tubo("Tronco", p, p + Vector3.up * 6f, 0.35f, "Tronco", t);
        for (int i = 0; i < 6; i++)
        {
            var h = CajaCentro("Hoja", p + Vector3.up * 6f, new Vector3(0.6f, 0.05f, 3.2f), "Hoja", t, false);
            h.transform.rotation = Quaternion.Euler(20f, i * 60f, 0f);
            h.transform.position += h.transform.rotation * new Vector3(0f, 0f, 1.4f);
        }
    }

    static void Auto(Transform g, Vector3 p, int color)
    {
        Transform a = Grupo("Auto_Estacionado", g);
        CajaCentro("Carroceria", p + new Vector3(0f, 0.6f, 0f), new Vector3(4.2f, 0.7f, 1.8f), "Camisa" + (color % 6), a);
        CajaCentro("Cabina", p + new Vector3(-0.2f, 1.2f, 0f), new Vector3(2.2f, 0.55f, 1.6f), "Vidrio", a, false);
        foreach (float dx in new[] { -1.35f, 1.35f })
            foreach (float dz in new[] { -0.85f, 0.85f })
                Tubo("Rueda", p + new Vector3(dx, 0.33f, dz - 0.12f), p + new Vector3(dx, 0.33f, dz + 0.12f), 0.66f, "Monitor", a);
    }

    static Transform PatioYZonaSegura()
    {
        Transform g = Grupo("Cancha_Futbol_PuntoEncuentro");
        Caja("Cancha_Futbol_Cesped", new Vector3(30f, 0f, 6f), new Vector3(66f, 0.04f, 60f), "Cesped", g);
        foreach (float x in new[] { 31f, 65f }) Caja("Linea_Banda", new Vector3(x - 0.06f, 0.04f, 7f), new Vector3(x + 0.06f, 0.05f, 59f), "Linea", g, false);
        foreach (float z in new[] { 7f, 33f, 59f }) Caja("Linea_Fondo_Centro", new Vector3(31f, 0.04f, z - 0.06f), new Vector3(65f, 0.05f, z + 0.06f), "Linea", g, false);
        foreach (float z in new[] { 7f, 59f })
        {
            float s = z < 30f ? 1f : -1f;
            Caja("Linea_Area", new Vector3(40f, 0.04f, z + s * 8f - 0.06f), new Vector3(56f, 0.05f, z + s * 8f + 0.06f), "Linea", g, false);
            foreach (float x in new[] { 44.3f, 51.7f }) Tubo("Arco_Poste", new Vector3(x, 0f, z), new Vector3(x, 2.44f, z), 0.12f, "Linea", g);
            Tubo("Arco_Travesano", new Vector3(44.3f, 2.44f, z), new Vector3(51.7f, 2.44f, z), 0.12f, "Linea", g);
        }
        Caja("Caminera_Salida_Emergencia", new Vector3(25.4f, 0f, 31f), new Vector3(31f, 0.03f, 37f), "PisoPasillo", g, false);

        var zona = new GameObject("ZonaSegura");
        zona.transform.SetParent(g, false);
        zona.transform.position = new Vector3(48f, 2f, 33f);
        var caja = zona.AddComponent<BoxCollider>();
        caja.size = new Vector3(32f, 4f, 48f);
        caja.isTrigger = true;
        var rb = zona.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        zona.AddComponent<ZonaSegura>();
        var t = Texto3D("PUNTO DE ENCUENTRO", new Vector3(30.55f, 3.5f, 33f), Quaternion.Euler(0f, 90f, 0f), 6f, Color.green, g);
        t.rectTransform.sizeDelta = new Vector2(8f, 1.2f);
        CajaCentro("Cartel_Poste", new Vector3(30.4f, 1.5f, 33f), new Vector3(0.15f, 3f, 0.15f), "Metal", g, false);
        return Punto("PuntoEncuentro", new Vector3(48f, 0.05f, 33f), g);
    }

    // ------------------------------------------------------------------ edificio
    struct Ambiente236 { public bool oeste; public float z0, z1; public string nombre; public string tipo; public int piso; }
    const float ZPasillo = 24f;   // el pasillo largo de aulas empieza detrás del hall de gradas/ascensor

    // Franja Z 24-66: aulas/laboratorios a ambos lados del pasillo y baños al FONDO
    // (izquierda = hombres, derecha = mujeres, mirando hacia el fondo).
    static List<Ambiente236> Distribucion(int piso)
    {
        var l = new List<Ambiente236>();
        void A(bool oeste, float z0, float z1, string n, string t) => l.Add(new Ambiente236 { oeste = oeste, z0 = z0, z1 = z1, nombre = n, tipo = t, piso = piso });
        if (piso == 0)
        {
            A(true, 24, 34, "Centro Interno de Sistemas", "oficina"); A(true, 34, 46, "Aula 236-01", "aula"); A(true, 46, 58, "Aula 236-02", "aula");
            A(false, 24, 32, "Cajas", "cajas"); A(false, 32, 36, "Salida de Emergencia", "vestibulo");
            A(false, 36, 47, "Aula 236-03", "aula"); A(false, 47, 58, "Aula 236-04", "aula");
        }
        else if (piso < 4)
        {
            int b = piso * 10;
            float[] c = { 24f, 35.33f, 46.67f, 58f };
            for (int k = 0; k < 3; k++) A(true, c[k], c[k + 1], "Aula 236-" + (b + k + 1), "aula");
            for (int k = 0; k < 3; k++) A(false, c[k], c[k + 1], "Aula 236-" + (b + k + 4), "aula");
        }
        else
        {
            A(true, 24, 41, "Laboratorio de Cómputo 1", "lab"); A(true, 41, 58, "Laboratorio de Cómputo 2", "lab");
            A(false, 24, 41, "Laboratorio de Redes y Telecom.", "lab"); A(false, 41, 58, "Laboratorio de Cómputo 3", "lab");
        }
        A(true, 58, 66, "Baño Hombres", "banos");
        A(false, 58, 66, "Baño Mujeres", "banos");
        return l;
    }

    static Vector3 CentroAmbiente(int piso, string nombreContiene)
    {
        foreach (var a in Distribucion(piso))
            if (a.nombre.Contains(nombreContiene))
                return new Vector3(a.oeste ? 5f : 19f, Y(piso), (a.z0 + a.z1) / 2f);
        return new Vector3(12f, Y(piso), 45f);
    }

    static Bounds LimitesAmbiente(int piso, string nombreContiene)
    {
        foreach (var a in Distribucion(piso))
            if (a.nombre.Contains(nombreContiene))
                return new Bounds(new Vector3(a.oeste ? 5f : 19f, Y(piso) + 1.5f, (a.z0 + a.z1) / 2f), new Vector3(9.6f, 3f, a.z1 - a.z0 - 0.4f));
        return new Bounds();
    }

    static void LucesSala(Transform g, float xc, float y, float z0, float z1, string nombre, bool alongZ = false)
    {
        float largo = z1 - z0;
        int nl = largo > 12f ? 2 : 1;
        for (int k = 0; k < nl; k++)
            lucesNormales.Add(Luz("Luz_" + nombre, new Vector3(xc, y + 2.9f, z0 + largo * (k + 0.5f) / nl), new Color(1f, 0.97f, 0.92f), 3.2f, 12f, g));
        int nLum = largo > 15f ? 3 : 2;
        for (int k = 0; k < nLum; k++) Fluorescente(g, new Vector3(xc, y + 3f, z0 + largo * (k + 0.5f) / nLum), alongZ);
    }

    static void ConstruirPiso(int p)
    {
        Transform g = Grupo(NombrePiso[p]);
        float y = Y(p);
        float yb = p == 0 ? 0f : y - 0.25f;
        // Losas (en el hueco de la escalera X 0-10, Z 12-24 sólo va el descanso activo).
        Caja("Losa_Frontal", new Vector3(0f, yb, 0f), new Vector3(Ancho, y, 12f), "PisoCeramica", g);
        Caja("Losa_Hall", new Vector3(10f, yb, 12f), new Vector3(Ancho, y, ZPasillo), "PisoCeramica", g);
        Caja("Losa_Aulas", new Vector3(0f, yb, ZPasillo), new Vector3(Ancho, y, Largo), "PisoCeramica", g);
        if (p == 0) Caja("Losa_Escalera", new Vector3(0f, yb, 12f), new Vector3(10f, y, ZPasillo), "PisoCeramica", g);
        else if (p % 2 == 1) Caja("Descanso_Escalera", new Vector3(0f, yb, 22f), new Vector3(10f, y, 24f), "Terrazo", g);
        else Caja("Descanso_Escalera", new Vector3(0f, yb, 12f), new Vector3(10f, y, 14f), "Terrazo", g);
        Caja("Piso_Pasillo", new Vector3(10f, y, ZPasillo), new Vector3(14f, y + 0.005f, Largo), "PisoPasillo", g, false);
        Caja("Piso_Hall", new Vector3(10.1f, y, 12.1f), new Vector3(Ancho - 0.1f, y + 0.005f, ZPasillo), "PisoPasillo", g, false);

        // Muros exteriores con ventanas reales (vanos con vidrio transparente).
        var puertasFrente = new List<Vector2>(); var abiertoFrente = new List<Vector2>();
        var puertasFondo = new List<Vector2>(); var puertasEste = new List<Vector2>();
        if (p == 0) { puertasFrente.Add(new Vector2(10.2f, 13.8f)); puertasFondo.Add(new Vector2(10.2f, 13.8f)); puertasEste.Add(new Vector2(32.4f, 35.6f)); }
        if (p == 1) abiertoFrente.Add(new Vector2(6f, 16f));    // balcón abierto sobre el pórtico
        var banos = new List<Vector2> { new Vector2(58f, 66f) };
        MuroExterior(g, false, 0f, 0f, Ancho, y, puertasFrente, abiertoFrente, null, null);
        MuroExterior(g, false, Largo, 0f, Ancho, y, puertasFondo, null, null, null);
        MuroExterior(g, true, 0f, 0f, Largo, y, null, null, null, banos);
        MuroExterior(g, true, Ancho, 0f, Largo, y, puertasEste, null, new List<Vector2> { new Vector2(14.6f, 19.4f) }, banos);
        if (p == 1) Balcon(g, y);
        FranjaFrontal(g, p, y);
        HallYEscalera(g, p, y);

        // Pasillo largo de aulas (Z 24-66).
        var oesteHuecos = new List<Vector2>(); var esteHuecos = new List<Vector2>();
        foreach (var a in Distribucion(p))
        {
            float xMuro = a.oeste ? 10f : 14f;
            if (a.tipo == "vestibulo") (a.oeste ? oesteHuecos : esteHuecos).Add(new Vector2(a.z0 + 0.3f, a.z1 - 0.3f));
            else
            {
                bool doble = a.tipo == "lab";
                // El acceso del Lab. de Cómputo 1 (Piso 4) lleva la puerta cortahumo (misión).
                bool cortahumo = p == 4 && a.nombre.Contains("Cómputo 1");
                float zPuerta = a.tipo == "banos" ? a.z1 - 3f : a.z1 - 2f;
                (a.oeste ? oesteHuecos : esteHuecos).Add(Hueco(zPuerta));
                if (doble) { if (!cortahumo) PuertaVidrio(g, xMuro, zPuerta, y, a.oeste); }
                else PuertaMadera(g, xMuro, zPuerta, y, a.oeste);
                PlacaPuerta(g, a, xMuro, zPuerta, y);
                if (a.tipo == "aula" || a.tipo == "lab") Mural(g, a.oeste, xMuro, zPuerta - 1.5f, y);
                if (doble)
                {
                    float z2 = a.z0 + 2f;
                    (a.oeste ? oesteHuecos : esteHuecos).Add(Hueco(z2));
                    PuertaVidrio(g, xMuro, z2, y, a.oeste);
                }
            }
            if (a.z1 < Largo) MuroX(g, a.z1, a.oeste ? 0f : 14f, a.oeste ? 10f : Ancho, y, "ParedBlanca");
            Mobiliario(g, a, y);
            LucesSala(g, a.oeste ? 5f : 19f, y, a.z0, a.z1, a.nombre);
        }
        // Inicio de las aulas este (Z = 24). En PB lleva las ventanillas de CAJAS hacia el hall.
        if (p == 0)
        {
            Transform cj = Grupo("Ventanillas_Cajas", g);
            MuroX(cj, ZPasillo, 14f, Ancho, y, "ParedBlanca", Hueco(17f, 2.2f), Hueco(21f, 2.2f));
            foreach (float x in new[] { 17f, 21f })
            {
                CajaCentro("Mostrador_Caja", new Vector3(x, y + 0.52f, ZPasillo), new Vector3(2.2f, 1.04f, 0.3f), "Granito", cj);
                var v = CajaCentro("Vidrio_Caja", new Vector3(x, y + 1.95f, ZPasillo), new Vector3(2.2f, 0.7f, 0.03f), "VidrioClaro", cj);
                v.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            CajaCentro("Letrero_Cajas_Fondo", new Vector3(19f, y + 2.65f, ZPasillo - 0.13f), new Vector3(4.4f, 0.5f, 0.03f), "AzulMarino", cj, false);
            var tc = Texto3D("CAJAS", new Vector3(19f, y + 2.65f, ZPasillo - 0.15f), Quaternion.identity, 3f, Color.white, cj);
            tc.rectTransform.sizeDelta = new Vector2(4f, 0.45f);
        }
        else MuroX(g, ZPasillo, 14f, Ancho, y, "ParedBlanca");
        MuroZ(g, 10f, ZPasillo, Largo, y, "ParedBlanca", oesteHuecos.ToArray());
        MuroZ(g, 14f, ZPasillo, Largo, y, "ParedBlanca", esteHuecos.ToArray());
        DetallesPasillo(g, y, oesteHuecos, esteHuecos);
        Caja("CieloRaso_Frontal", new Vector3(0.1f, y + 3.02f, 0.1f), new Vector3(Ancho - 0.1f, y + 3.05f, 11.9f), "Techo", g, false);
        Caja("CieloRaso_Hall", new Vector3(10.1f, y + 3.02f, 12f), new Vector3(Ancho - 0.1f, y + 3.05f, ZPasillo), "Techo", g, false);
        Caja("CieloRaso_Aulas", new Vector3(0.1f, y + 3.02f, ZPasillo), new Vector3(Ancho - 0.1f, y + 3.05f, Largo - 0.1f), "Techo", g, false);

        for (float z = 29f; z < Largo; z += 10f)
        {
            lucesNormales.Add(Luz("Luz_Pasillo", new Vector3(12f, y + 2.9f, z), new Color(1f, 0.97f, 0.92f), 2.6f, 10f, g));
            Fluorescente(g, new Vector3(12f, y + 3f, z - 2.5f), true);
            Fluorescente(g, new Vector3(12f, y + 3f, z), true);
            Fluorescente(g, new Vector3(12f, y + 3f, z + 2.5f), true);
        }
        foreach (var pe in new[] { new Vector3(17f, 0f, 18f), new Vector3(12f, 0f, 32f), new Vector3(12f, 0f, 46f), new Vector3(12f, 0f, 60f) })
        {
            lucesEmergencia.Add(Luz("Luz_Emergencia", new Vector3(pe.x, y + 2.7f, pe.z), new Color(1f, 0.85f, 0.6f), 1.2f, 10f, g));
            if (pe.x == 12f) CajaCentro("Equipo_LuzEmergencia", new Vector3(10.15f, y + 2.6f, pe.z), new Vector3(0.12f, 0.15f, 0.5f), "Linea", g, false);
        }
        foreach (float z in new[] { 28f, 52f })
        {
            lucesAlarma.Add(Luz("Baliza_Alarma", new Vector3(12f, y + 2.8f, z), new Color(1f, 0.1f, 0.05f), 0f, 12f, g));
            CajaCentro("Baliza", new Vector3(13.85f, y + 2.7f, z), new Vector3(0.15f, 0.2f, 0.2f), "Rojo", g, false);
        }
        // Señales de salida (el frente del panel mira a quien la lee).
        float zEsc = p % 2 == 0 ? 13.1f : 22.9f;
        Senal(g, new Vector3(10.15f, y + 2.45f, zEsc), Quaternion.Euler(0f, 90f, 0f), "Senal_Gradas_" + p);
        Senal(g, new Vector3(12f, y + 2.45f, 30f), Quaternion.identity, "Senal_Pasillo_" + p);
        if (p == 0)
        {
            Senal(g, new Vector3(12f, y + 2.45f, 0.15f), Quaternion.identity, "Senal_SalidaPrincipal");
            Senal(g, new Vector3(23.85f, y + 2.45f, 34f), Quaternion.Euler(0f, -90f, 0f), "Senal_SalidaEmergencia_Cancha");
            senalesSur.Add(Senal(g, new Vector3(12f, y + 2.45f, 65.85f), Quaternion.Euler(0f, 180f, 0f), "Senal_SalidaTrasera"));
        }
        if (p == Pisos - 1) Caja("Losa_Techo", new Vector3(0f, Y(Pisos) - 0.25f, 0f), new Vector3(Ancho, Y(Pisos), Largo), "Techo", g);
    }

    // Muro exterior con vanos reales: antepecho, dintel, machones y vidrio transparente.
    static void MuroExterior(Transform g, bool alongZ, float c, float a0, float a1, float y, List<Vector2> puertas, List<Vector2> abiertos, List<Vector2> ciegos, List<Vector2> altas)
    {
        Transform f = Grupo("Muro_Exterior", g);
        puertas = puertas ?? new List<Vector2>(); abiertos = abiertos ?? new List<Vector2>();
        ciegos = ciegos ?? new List<Vector2>(); altas = altas ?? new List<Vector2>();
        GameObject B(string n, float s0, float s1, float y0, float y1, string mat, float grosor)
            => alongZ ? Caja(n, new Vector3(c - grosor / 2, y0, s0), new Vector3(c + grosor / 2, y1, s1), mat, f)
                      : Caja(n, new Vector3(s0, y0, c - grosor / 2), new Vector3(s1, y1, c + grosor / 2), mat, f);
        foreach (var h in puertas) B("Dintel", h.x, h.y, y + 2.3f, y + AltoMuro, "ParedBlanca", Muro);
        foreach (Vector2 seg in Segmentos(a0, a1, puertas.Concat(abiertos), 0f))
        {
            float L = seg.y - seg.x;
            int n = Mathf.FloorToInt((L - 0.5f) / 2.5f);
            if (n < 1) { B("Muro", seg.x, seg.y, y, y + AltoMuro, "ParedBlanca", Muro); continue; }
            float pier = (L - n * 2.0f) / (n + 1);
            float s = seg.x;
            for (int i = 0; i < n; i++)
            {
                B("Machon", s, s + pier, y, y + AltoMuro, "ParedBlanca", Muro);
                float w0 = s + pier, w1 = w0 + 2.0f;
                if (ciegos.Any(r => w1 > r.x && w0 < r.y)) B("Muro", w0, w1, y, y + AltoMuro, "ParedBlanca", Muro);
                else
                {
                    float yAnt = altas.Any(r => w1 > r.x && w0 < r.y) ? 1.8f : 0.9f;
                    B("Antepecho", w0, w1, y, y + yAnt, "ParedBlanca", Muro);
                    B("Dintel_Ventana", w0, w1, y + 2.45f, y + AltoMuro, "ParedBlanca", Muro);
                    var v = B("Vidrio_Ventana", w0, w1, y + yAnt, y + 2.45f, "VidrioClaro", 0.03f);
                    v.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    float m = (w0 + w1) / 2f;
                    var pl = B("Parteluz_Aluminio", m - 0.03f, m + 0.03f, y + yAnt, y + 2.45f, "Aluminio", 0.06f);
                    Object.DestroyImmediate(pl.GetComponent<Collider>());
                }
                s = w1;
            }
            B("Machon", s, seg.y, y, y + AltoMuro, "ParedBlanca", Muro);
        }
    }

    static void PlacaTexto(Transform g, string txt, Vector3 pos, float rotY, float ancho)
    {
        var rot = Quaternion.Euler(0f, rotY, 0f);
        var placa = CajaCentro("Placa_" + txt, pos, new Vector3(ancho, 0.4f, 0.03f), "PlacaAzul", g, false);
        placa.transform.rotation = rot;
        var t = Texto3D(txt, pos - rot * Vector3.forward * 0.025f, rot, 1.4f, Color.white, g);
        t.rectTransform.sizeDelta = new Vector2(ancho - 0.06f, 0.36f);
        t.enableAutoSizing = true; t.fontSizeMin = 0.2f; t.fontSizeMax = 1.4f;
    }

    static void Escudo(Transform g, string nombre, Vector3 centro, string texto, float rotY, float diametro)
    {
        Quaternion rot = Quaternion.Euler(0f, rotY, 0f);
        Vector3 haciaVisor = rot * Vector3.back;
        foreach (var (d, mat, off) in new[] { (diametro, "AzulMarino", 0f), (diametro * 0.8f, "Linea", 0.015f) })
        {
            var disco = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disco.name = nombre;
            disco.transform.SetParent(g, false);
            disco.transform.position = centro + haciaVisor * off;
            disco.transform.rotation = rot * Quaternion.Euler(90f, 0f, 0f);
            disco.transform.localScale = new Vector3(d, 0.01f, d);
            disco.GetComponent<Renderer>().sharedMaterial = mats[mat];
            Object.DestroyImmediate(disco.GetComponent<Collider>());
        }
        var t = Texto3D(texto, centro + haciaVisor * 0.035f, rot, diametro, mats["AzulMarino"].color, g);
        t.rectTransform.sizeDelta = new Vector2(diametro * 0.75f, diametro * 0.4f);
        t.enableAutoSizing = true; t.fontSizeMin = 0.2f; t.fontSizeMax = diametro * 2f;
    }

    static void PuertaVidrio(Transform g, float xMuro, float zCentro, float y, bool oeste)
    {
        float lado = oeste ? -1f : 1f;
        foreach (var (zBorde, dir) in new[] { (zCentro + AnchoPuerta / 2f, -1f), (zCentro - AnchoPuerta / 2f, 1f) })
        {
            float z = zBorde + dir * 0.03f;
            var v = Caja("Puerta_Vidrio_Abierta", new Vector3(xMuro + lado * 0.1f, y, z - 0.015f), new Vector3(xMuro + lado * 0.88f, y + 2.2f, z + 0.015f), "VidrioClaro", g, false);
            v.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Caja("Marco_Puerta_Aluminio", new Vector3(xMuro + lado * 0.1f, y + 2.14f, z - 0.025f), new Vector3(xMuro + lado * 0.88f, y + 2.2f, z + 0.025f), "Aluminio", g, false);
            Caja("Marco_Puerta_Aluminio", new Vector3(xMuro + lado * 0.1f, y, z - 0.025f), new Vector3(xMuro + lado * 0.88f, y + 0.08f, z + 0.025f), "Aluminio", g, false);
        }
    }

    static void Balcon(Transform g, float y)
    {
        Transform b = Grupo("Balcon_Piso1", g);
        var col = Caja("Baranda_Colision", new Vector3(6f, y, -0.05f), new Vector3(16f, y + 1.1f, 0.05f), "Barandal", b);
        col.GetComponent<Renderer>().enabled = false;
        for (float x = 6.1f; x <= 16f; x += 1.1f) Tubo("Parante_Metal", new Vector3(x, y, 0f), new Vector3(x, y + 1.0f, 0f), 0.05f, "Barandal", b);
        foreach (float h in new[] { 0.3f, 0.55f, 0.8f }) Tubo("Baranda_Horizontal", new Vector3(6f, y + h, 0f), new Vector3(16f, y + h, 0f), 0.035f, "Barandal", b);
        CajaCentro("Pasamanos_Madera", new Vector3(11f, y + 1.05f, 0f), new Vector3(10f, 0.08f, 0.14f), "Madera", b, false);
        foreach (float x in new[] { 7f, 15f })
        {
            CajaCentro("Macetero", new Vector3(x, y + 0.3f, 1.2f), new Vector3(0.7f, 0.6f, 0.7f), "Concreto", b);
            CajaCentro("Planta", new Vector3(x, y + 0.85f, 1.2f), new Vector3(0.8f, 0.6f, 0.8f), "Seto", b, false);
        }
    }

    // Franja frontal (Z 0-12): al subir las gradas, girando a la derecha.
    static void FranjaFrontal(Transform g, int p, float y)
    {
        Transform f = Grupo("Franja_Frontal", g);
        string M = "ParedBlanca";
        if (p == 0)
        {
            Transform hall = Grupo("Hall_Ingreso", f);
            MuroX(f, 12f, 0f, Ancho, y, M, new Vector2(10.2f, 13.8f));
            Transform sd = Grupo("Sala_Docentes", f);
            MuroZ(sd, 14f, 0f, 12f, y, M, Hueco(9f));
            PuertaMadera(sd, 14f, 9f, y, false);
            PlacaTexto(sd, "SALA DE DOCENTES", new Vector3(13.88f, y + 2.62f, 9f), 90f, 1.8f);
            CajaCentro("Mesa_Docentes", new Vector3(19f, y + 0.75f, 5.5f), new Vector3(1.6f, 0.06f, 6f), "Madera", sd);
            for (float z = 3f; z <= 8.2f; z += 1.3f)
                foreach (float x in new[] { 17.7f, 20.3f })
                    CajaCentro("Silla_Docentes", new Vector3(x, y + 0.45f, z), new Vector3(0.45f, 0.08f, 0.45f), "Silla", sd, false);
            CajaCentro("Estante_Docentes", new Vector3(23.6f, y + 1f, 10.5f), new Vector3(0.5f, 2f, 2f), "Madera", sd);
            LucesSala(sd, 19f, y, 0f, 12f, "Sala_Docentes");
            // Hall de ingreso: sillas de espera, pizarrón café, pantalla, tachos y escudos.
            foreach (float x in new[] { 2.6f, 5.2f })
            {
                CajaCentro("Banca_Metal_Espera", new Vector3(x, y + 0.22f, 6f), new Vector3(0.5f, 0.44f, 5.6f), "Metal", hall);
                for (float z = 3.5f; z <= 8.6f; z += 0.62f)
                {
                    CajaCentro("Silla_Espera", new Vector3(x, y + 0.47f, z), new Vector3(0.46f, 0.05f, 0.46f), "AsientoAzul", hall, false);
                    CajaCentro("Respaldo_Espera", new Vector3(x + 0.22f, y + 0.72f, z), new Vector3(0.04f, 0.45f, 0.46f), "AsientoAzul", hall, false);
                }
            }
            CajaCentro("Pizarron_Cafe", new Vector3(13.86f, y + 1.5f, 4f), new Vector3(0.05f, 1.2f, 3.6f), "PanelCafe", hall, false);
            CajaCentro("Pantalla_Hall", new Vector3(8.6f, y + 2.1f, 11.86f), new Vector3(1.3f, 0.75f, 0.06f), "Monitor", hall, false);
            CajaCentro("Tacho_Azul", new Vector3(9.4f, y + 0.4f, 1.0f), new Vector3(0.45f, 0.8f, 0.45f), "PlacaAzul", hall);
            CajaCentro("Tacho_Rojo", new Vector3(9.4f, y + 0.4f, 1.6f), new Vector3(0.45f, 0.8f, 0.45f), "Rojo", hall);
            Escudo(hall, "Escudo_FICCT_Hall", new Vector3(2.4f, y + 2.0f, 11.86f), "FICCT", 0f, 1.4f);
            Escudo(hall, "Escudo_UAGRM_Hall", new Vector3(5.2f, y + 2.0f, 11.86f), "UAGRM", 0f, 1.4f);
            var lema = Texto3D("¡Transparente y Emprendedora!", new Vector3(3.8f, y + 1.05f, 11.86f), Quaternion.identity, 1.2f, mats["AzulMarino"].color, hall);
            lema.rectTransform.sizeDelta = new Vector2(4f, 0.4f);
            LucesSala(hall, 5f, y, 0f, 12f, "Hall_Ingreso");
            LucesSala(hall, 12f, y, 0f, 12f, "Hall_Ingreso_Centro", true);
        }
        else if (p == 1)
        {
            MuroX(f, 12f, 0f, Ancho, y, M, new Vector2(10.2f, 15.8f), Hueco(19.8f));
            MuroZ(f, 6f, 0f, 12f, y, M, Hueco(9f));
            PuertaMadera(f, 6f, 9f, y, true);
            MuroZ(f, 16f, 0f, 12f, y, M);
            PlacaTexto(f, "BALCÓN", new Vector3(13f, y + 2.62f, 12.12f), 180f, 1.6f);
            PlacaTexto(f, "CPD", new Vector3(19.8f, y + 2.62f, 12.12f), 180f, 1.6f);
            PlacaTexto(f, "SALA DE REUNIONES", new Vector3(6.12f, y + 2.62f, 9f), -90f, 1.8f);
            Transform cpd = Grupo("CPD_Centro_Procesamiento_Datos", f);
            for (int i = 0; i < 4; i++) CajaCentro("Rack_CPD", new Vector3(23.3f, y + 1.0f, 2f + i * 1.6f), new Vector3(0.8f, 2f, 0.7f), "Rack", cpd);
            CajaCentro("Escritorio_CPD", new Vector3(18f, y + 0.75f, 3f), new Vector3(1.2f, 0.05f, 2.4f), "MesaClara", cpd);
            CajaCentro("Mesa_Reuniones", new Vector3(3f, y + 0.75f, 5.5f), new Vector3(1.4f, 0.06f, 4.5f), "Madera", f);
            LucesSala(f, 11f, y, 0f, 12f, "Balcon");
            LucesSala(cpd, 20f, y, 0f, 12f, "CPD");
            LucesSala(f, 3f, y, 0f, 12f, "Sala_Reuniones");
        }
        else if (p == 2 || p == 3)
        {
            MuroX(f, 12f, 0f, Ancho, y, M, Hueco(11f), Hueco(17f));
            MuroZ(f, 12f, 0f, 12f, y, M);
            string a = p == 2 ? "DIRECCIÓN DE CARRERA ING. INFORMÁTICA" : "DIRECCIÓN DE CARRERA REDES Y TELECOM.";
            string b = "DIRECCIÓN DE CARRERA ING. EN SISTEMAS";
            Transform da = Grupo("Direccion_Carrera_" + p, f);
            PlacaTexto(da, a, new Vector3(11f, y + 2.62f, 12.12f), 180f, 1.55f);
            if (p == 2) PlacaTexto(da, b, new Vector3(17f, y + 2.62f, 12.12f), 180f, 2.4f);
            else OficinaDecano(f, y);   // Piso 3: X 12-24, Z 0-12
            foreach (float x in p == 2 ? new[] { 6f, 18f } : new[] { 6f })
            {
                CajaCentro("Escritorio", new Vector3(x, y + 0.75f, 5f), new Vector3(2.4f, 0.05f, 1.2f), "Madera", da);
                CajaCentro("Silla_Oficina", new Vector3(x, y + 0.45f, 4f), new Vector3(0.5f, 0.08f, 0.5f), "Silla", da, false);
                CajaCentro("Estante", new Vector3(x - 3f, y + 1f, 0.5f), new Vector3(2.5f, 2f, 0.5f), "Madera", da);
            }
            LucesSala(da, 6f, y, 0f, 12f, "Direccion_A");
            if (p == 2) LucesSala(da, 18f, y, 0f, 12f, "Direccion_B");
        }
        else
        {
            MuroX(f, 12f, 0f, Ancho, y, M, Hueco(11f), Hueco(19f));
            Auditorio(f, y);
        }
    }

    // Oficina del Decano (Piso 3, franja frontal X 12-24, Z 0-12; puerta desde el hall en X = 17):
    // escritorio ejecutivo de madera oscura, sillón de cuero, dos sillas de visita, librero, escudo FICCT,
    // alfombra y buena iluminación. El acceso (X 14-18) y la zona oeste (X 13-16) quedan libres.
    static readonly Vector3 PosDecanoLocal = new Vector3(14.6f, 0f, 7.6f);
    static void OficinaDecano(Transform f, float y)
    {
        Transform o = Grupo("Oficina_Decano", f);
        // Placa exterior grande sobre la puerta (mira al hall) y placa interior.
        CajaCentro("Placa_Oficina_Decano_Fondo", new Vector3(17f, y + 2.62f, 12.13f), new Vector3(3.2f, 0.5f, 0.03f), "CartelDorado", o, false);
        var ext = Texto3D("OFICINA DECANO", new Vector3(17f, y + 2.62f, 12.16f), Quaternion.Euler(0f, 180f, 0f), 2.2f, new Color(1f, 0.84f, 0.2f), o);
        ext.rectTransform.sizeDelta = new Vector2(3.1f, 0.46f); ext.enableAutoSizing = true; ext.fontSizeMin = 0.3f; ext.fontSizeMax = 2.4f; ext.fontStyle = FontStyles.Bold;
        CajaCentro("Placa_Decanato_Fondo", new Vector3(20.6f, y + 2.35f, 11.87f), new Vector3(3.6f, 0.45f, 0.03f), "CartelDorado", o, false);
        var inte = Texto3D("DECANATO — MIGUEL PEINADO", new Vector3(20.6f, y + 2.35f, 11.84f), Quaternion.identity, 1.6f, new Color(1f, 0.84f, 0.2f), o);
        inte.rectTransform.sizeDelta = new Vector2(3.5f, 0.4f); inte.enableAutoSizing = true; inte.fontSizeMin = 0.2f; inte.fontSizeMax = 1.6f; inte.fontStyle = FontStyles.Bold;
        // Alfombra (sin colisión).
        Caja("Alfombra_Decano", new Vector3(16.5f, y, 2.2f), new Vector3(22.5f, y + 0.012f, 8.2f), "Alfombra", o, false);
        // Escritorio ejecutivo (sólido: no caminable) con tablero, faldón y accesorios.
        CajaCentro("Escritorio_Decano_Base", new Vector3(19.5f, y + 0.37f, 4.4f), new Vector3(2.4f, 0.74f, 1.0f), "MaderaDecano", o);
        CajaCentro("Escritorio_Decano_Tablero", new Vector3(19.5f, y + 0.77f, 4.4f), new Vector3(2.7f, 0.06f, 1.2f), "MaderaDecano", o, false);
        CajaCentro("Monitor_Decano", new Vector3(19.0f, y + 1.05f, 4.0f), new Vector3(0.6f, 0.38f, 0.04f), "Monitor", o, false);
        CajaCentro("Carpetas_Decano", new Vector3(20.4f, y + 0.83f, 4.6f), new Vector3(0.35f, 0.06f, 0.45f), "Libros1", o, false);
        CajaCentro("Placa_Escritorio_Decano", new Vector3(19.5f, y + 0.86f, 4.9f), new Vector3(0.45f, 0.1f, 0.04f), "RolexOro", o, false);
        // Sillón ejecutivo de cuero detrás del escritorio.
        CajaCentro("Silla_Ejecutiva_Asiento", new Vector3(19.5f, y + 0.25f, 3.1f), new Vector3(0.7f, 0.5f, 0.65f), "CueroNegro", o);
        CajaCentro("Silla_Ejecutiva_Respaldo", new Vector3(19.5f, y + 0.95f, 2.75f), new Vector3(0.7f, 0.95f, 0.12f), "CueroNegro", o, false);
        // Dos sillas de visita frente al escritorio.
        foreach (float x in new[] { 18.8f, 20.2f })
        {
            CajaCentro("Silla_Visita", new Vector3(x, y + 0.23f, 5.8f), new Vector3(0.5f, 0.46f, 0.5f), "MaderaDecano", o);
            CajaCentro("Silla_Visita_Respaldo", new Vector3(x, y + 0.75f, 6.02f), new Vector3(0.5f, 0.6f, 0.06f), "CueroNegro", o, false);
        }
        // Librero contra el muro este, con libros de colores.
        CajaCentro("Estante_Librero_Decano", new Vector3(23.55f, y + 1.1f, 7.5f), new Vector3(0.5f, 2.2f, 3.2f), "MaderaDecano", o);
        for (int k = 0; k < 4; k++)
            for (int j = 0; j < 3; j++)
                CajaCentro("Libros", new Vector3(23.27f, y + 0.4f + k * 0.5f, 6.3f + j * 1.1f), new Vector3(0.06f, 0.32f, 0.9f), "Libros" + ((k + j) % 3), o, false);
        // Escudo FICCT y cuadro UAGRM en el muro oeste (X = 12), mirando hacia el interior.
        Escudo(o, "Escudo_FICCT_Decano", new Vector3(12.13f, y + 1.9f, 4.5f), "FICCT", -90f, 1.1f);
        Escudo(o, "Escudo_UAGRM_Decano", new Vector3(12.13f, y + 1.9f, 9.5f), "UAGRM", -90f, 0.8f);
        // Bandera boliviana en un mástil (sin colisión) junto al librero.
        Tubo("Mastil_Bandera", new Vector3(23.2f, y, 1.0f), new Vector3(23.2f, y + 2.2f, 1.0f), 0.04f, "Metal", o);
        string[] franjas = { "PanoRojo", "Amarillo", "VerdeBandera" };
        for (int k = 0; k < 3; k++)
            CajaCentro("Bandera_Franja", new Vector3(23.2f, y + 2.05f - k * 0.14f, 1.45f), new Vector3(0.02f, 0.14f, 0.85f), franjas[k], o, false);
        // Iluminación cálida y luminosa.
        LucesSala(o, 18f, y, 0f, 12f, "Oficina_Decano");
        lucesNormales.Add(Luz("Luz_Decano_Calida", new Vector3(19.5f, y + 2.6f, 5f), new Color(1f, 0.93f, 0.8f), 2.2f, 8f, o));
    }

    // Auditorio del Piso 4 (fotos oficiales FICCT 2026): parquet cálido en cuadros, telón rojo,
    // cortinas azul marino, cielorraso blanco con luminarias, sillas plásticas blancas y mesa con mantel azul.
    static void Auditorio(Transform f, float y)
    {
        Transform a = Grupo("Auditorio", f);
        PlacaTexto(a, "AUDITORIO", new Vector3(15f, y + 2.62f, 12.12f), 180f, 2.4f);
        for (int i = 0; i < 10; i++)
            for (int k = 0; k < 5; k++)
                Caja("Parquet", new Vector3(0.1f + i * 2.38f, y, 0.1f + k * 2.36f), new Vector3(0.1f + (i + 1) * 2.38f, y + 0.008f, 0.1f + (k + 1) * 2.36f), (i + k) % 2 == 0 ? "Parquet" : "ParquetOscuro", a, false);
        Caja("Escenario_Auditorio", new Vector3(0.1f, y, 1f), new Vector3(3.2f, y + 0.4f, 11f), "Parquet", a);
        Caja("Telon_Rojo", new Vector3(0.12f, y + 0.4f, 1.2f), new Vector3(0.32f, y + 3.0f, 10.8f), "Telon", a, false);
        foreach (var s in new[] { new Vector2(3.4f, 10.1f), new Vector2(11.9f, 18.1f), new Vector2(19.9f, 23.9f) })
            Caja("Cortina_AzulMarino", new Vector3(s.x, y + 0.1f, 11.7f), new Vector3(s.y, y + 2.95f, 11.88f), "Cortina", a, false);
        Caja("Cortina_AzulMarino", new Vector3(23.7f, y + 0.1f, 0.3f), new Vector3(23.88f, y + 2.95f, 2.2f), "Cortina", a, false);
        Caja("Cortina_AzulMarino", new Vector3(23.7f, y + 0.1f, 9.8f), new Vector3(23.88f, y + 2.95f, 11.7f), "Cortina", a, false);
        CajaCentro("Mesa_Frontal_Mantel_Azul", new Vector3(2f, y + 0.4f + 0.38f, 6f), new Vector3(0.8f, 0.76f, 4f), "MantelAzul", a, false);
        CajaCentro("Soporte_Monitor", new Vector3(2.6f, y + 0.4f + 0.7f, 9.6f), new Vector3(0.1f, 1.4f, 0.1f), "Metal", a, false);
        CajaCentro("Pantalla_Auditorio", new Vector3(2.6f, y + 0.4f + 1.7f, 9.6f), new Vector3(0.08f, 0.9f, 1.6f), "Monitor", a, false);
        Escudo(a, "Escudo_FICCT_Auditorio", new Vector3(0.35f, y + 2.4f, 6f), "FICCT", -90f, 0.9f);
        for (float x = 5.5f; x < 22.5f; x += 1.1f)
            for (float z = 1.2f; z < 11f; z += 0.62f)
            {
                if (z > 5.5f && z < 6.5f) continue;   // pasillo central
                CajaCentro("Silla_Plastica_Blanca", new Vector3(x, y + 0.45f, z), new Vector3(0.45f, 0.05f, 0.45f), "PlasticoBlanco", a, false);
                CajaCentro("Respaldo_Plastico", new Vector3(x + 0.21f, y + 0.72f, z), new Vector3(0.04f, 0.45f, 0.45f), "PlasticoBlanco", a, false);
            }
        foreach (float x in new[] { 6f, 12f, 18f })
            foreach (float z in new[] { 3f, 9f })
            {
                var lum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                lum.name = "Luminaria_Circular";
                lum.transform.SetParent(a, false);
                lum.transform.position = new Vector3(x, y + 3.0f, z);
                lum.transform.localScale = new Vector3(0.5f, 0.02f, 0.5f);
                lum.GetComponent<Renderer>().sharedMaterial = mats["Lampara"];
                Object.DestroyImmediate(lum.GetComponent<Collider>());
                lamparas.Add(lum.GetComponent<Renderer>());
            }
        LucesSala(a, 6f, y, 0f, 12f, "Auditorio_A");
        LucesSala(a, 12f, y, 0f, 12f, "Auditorio_B");
        LucesSala(a, 18f, y, 0f, 12f, "Auditorio_C");
    }

    // Hall de gradas y ascensor (X 10-24, Z 12-24) y caja de la escalera (X 0-10, Z 12-24).
    static void HallYEscalera(Transform g, int p, float y)
    {
        Transform h = Grupo("Hall_Gradas", g);
        Vector2 acceso = p % 2 == 0 ? new Vector2(12.2f, 14f) : new Vector2(22f, 23.8f);
        if (p == 0)
        {
            MuroZ(h, 10f, 12f, ZPasillo, y, "ParedBlanca", acceso, new Vector2(16.5f, 19.5f));
            Caja("Mostrador_Llaves", new Vector3(9.9f, y, 16.5f), new Vector3(10.1f, y + 0.95f, 19.5f), "Madera", h);
            // Casita del encargado de llaves bajo las gradas, frente al ascensor.
            Transform c = Grupo("Caseta_Encargado_Llaves", h);
            Caja("Caseta_Cuerpo", new Vector3(5.7f, y, 15.6f), new Vector3(9.8f, y + 2.4f, 20.9f), "PanelCafe", c);
            Caja("Techo_Caseta", new Vector3(5.6f, y + 2.4f, 15.5f), new Vector3(9.9f, y + 2.55f, 21f), "Madera", c, false);
            CajaCentro("Ventanilla_Caseta", new Vector3(9.81f, y + 1.5f, 18f), new Vector3(0.02f, 0.9f, 2.6f), "Vidrio", c, false);
            PlacaTexto(h, "ENCARGADO DE LLAVES", new Vector3(10.13f, y + 2.62f, 18f), -90f, 2.6f);
        }
        else MuroZ(h, 10f, 12f, ZPasillo, y, "ParedBlanca", acceso);
        MuroX(h, ZPasillo, 0f, 10f, y, "ParedBlanca");
        Caja("Relleno", new Vector3(9.9f, y + AltoMuro, 12f), new Vector3(10.1f, y + AlturaPiso, ZPasillo), "ParedBlanca", h, false);
        Caja("Relleno", new Vector3(0f, y + AltoMuro, 11.9f), new Vector3(10f, y + AlturaPiso, 12.1f), "ParedBlanca", h, false);
        Caja("Relleno", new Vector3(0f, y + AltoMuro, 23.9f), new Vector3(10f, y + AlturaPiso, 24.1f), "ParedBlanca", h, false);
        var tp = Texto3D(p == 0 ? "PLANTA BAJA" : "PISO " + p, new Vector3(10.13f, y + 1.9f, 20.5f), Quaternion.Euler(0f, -90f, 0f), 2f, mats["AzulMarino"].color, h);
        tp.rectTransform.sizeDelta = new Vector2(2.5f, 0.5f);
        lucesNormales.Add(Luz("Luz_Hall", new Vector3(16f, y + 2.9f, 15f), new Color(1f, 0.97f, 0.92f), 3f, 12f, h));
        lucesNormales.Add(Luz("Luz_Hall", new Vector3(16f, y + 2.9f, 21f), new Color(1f, 0.97f, 0.92f), 3f, 12f, h));
        lucesNormales.Add(Luz("Luz_Gradas", new Vector3(5f, y + 2.9f, 18f), new Color(1f, 0.97f, 0.92f), 2.5f, 10f, h));
        Fluorescente(h, new Vector3(16f, y + 3f, 15f), false);
        Fluorescente(h, new Vector3(16f, y + 3f, 21f), false);
    }

    // Ascensor frente a las gradas, en la misma posición en los 5 niveles.
    static void Ascensor()
    {
        Transform g = Grupo("Ascensor");
        for (int p = 0; p < Pisos; p++)
        {
            float y = Y(p);
            Transform a = Grupo("Ascensor_" + NombrePiso[p], g);
            MuroZ(a, 21.8f, 15f, 19f, y, "ParedBlanca", Hueco(17f, 1.8f));
            MuroX(a, 15f, 21.8f, Ancho, y, "ParedBlanca");
            MuroX(a, 19f, 21.8f, Ancho, y, "ParedBlanca");
            CajaCentro("Puerta_Ascensor_Izq", new Vector3(21.85f, y + 1.1f, 16.55f), new Vector3(0.06f, 2.2f, 0.88f), "AceroInox", a);
            CajaCentro("Puerta_Ascensor_Der", new Vector3(21.85f, y + 1.1f, 17.45f), new Vector3(0.06f, 2.2f, 0.88f), "AceroInox", a);
            CajaCentro("Marco_Ascensor", new Vector3(21.68f, y + 2.25f, 17f), new Vector3(0.05f, 0.1f, 2.0f), "Aluminio", a, false);
            CajaCentro("Botonera_Ascensor", new Vector3(21.68f, y + 1.2f, 18.3f), new Vector3(0.04f, 0.3f, 0.15f), "AceroInox", a, false);
            CajaCentro("Boton_Subir", new Vector3(21.655f, y + 1.27f, 18.3f), new Vector3(0.02f, 0.05f, 0.05f), "Ayuda", a, false);
            CajaCentro("Boton_Bajar", new Vector3(21.655f, y + 1.13f, 18.3f), new Vector3(0.02f, 0.05f, 0.05f), "Ayuda", a, false);
            var t = Texto3D("ASCENSOR", new Vector3(21.66f, y + 2.55f, 17f), Quaternion.Euler(0f, 90f, 0f), 2f, mats["AzulMarino"].color, a);
            t.rectTransform.sizeDelta = new Vector2(2f, 0.35f);
            var n = Texto3D(p == 0 ? "PB" : p.ToString(), new Vector3(21.66f, y + 2.88f, 17f), Quaternion.Euler(0f, 90f, 0f), 1.6f, Color.red, a);
            n.rectTransform.sizeDelta = new Vector2(0.6f, 0.25f);
        }
    }

    // Fachada: retícula/brise-soleil de hormigón blanco, paño vertical rojo, letreros y escudos.
    static void FachadaExterior()
    {
        Transform g = Grupo("Fachada_BriseSoleil");
        float yTop = Y(Pisos) + 1.3f;
        for (float z = 0f; z <= Largo + 0.01f; z += 2.75f)
        {
            Caja("Aleta_Vertical", new Vector3(-0.7f, 0f, z - 0.08f), new Vector3(-0.1f, yTop, z + 0.08f), "Fachada", g, false);
            if (z < 31.5f || z > 36.5f) Caja("Aleta_Vertical", new Vector3(Ancho + 0.1f, 0f, z - 0.08f), new Vector3(Ancho + 0.7f, yTop, z + 0.08f), "Fachada", g, false);
        }
        for (float x = 0f; x <= Ancho + 0.01f; x += 2.4f)
        {
            if (x < 6f || x > 18f) Caja("Aleta_Vertical", new Vector3(x - 0.08f, 0f, -0.7f), new Vector3(x + 0.08f, yTop, -0.1f), "Fachada", g, false);
            if (x < 9.5f || x > 14.5f) Caja("Aleta_Vertical", new Vector3(x - 0.08f, 0f, Largo + 0.1f), new Vector3(x + 0.08f, yTop, Largo + 0.7f), "Fachada", g, false);
        }
        for (int p = 1; p <= Pisos; p++)
        {
            float y0 = Y(p) - 0.3f, y1 = Y(p) - 0.05f;
            Caja("Losa_Brise", new Vector3(-0.7f, y0, -0.7f), new Vector3(-0.1f, y1, Largo + 0.7f), "Fachada", g, false);
            Caja("Losa_Brise", new Vector3(Ancho + 0.1f, y0, -0.7f), new Vector3(Ancho + 0.7f, y1, Largo + 0.7f), "Fachada", g, false);
            Caja("Losa_Brise", new Vector3(-0.7f, y0, -0.7f), new Vector3(Ancho + 0.7f, y1, -0.1f), "Fachada", g, false);
            Caja("Losa_Brise", new Vector3(-0.7f, y0, Largo + 0.1f), new Vector3(Ancho + 0.7f, y1, Largo + 0.7f), "Fachada", g, false);
        }
        Caja("Pano_Rojo_Vertical", new Vector3(18.6f, Y(1) - 0.3f, -0.8f), new Vector3(21.4f, yTop, -0.15f), "PanoRojo", g, false);
        Caja("Panel_Escudos", new Vector3(1.0f, Y(2) + 0.2f, -0.86f), new Vector3(9.0f, Y(3) + 0.6f, -0.72f), "ParedBlanca", g, false);
        Escudo(g, "Escudo_FICCT", new Vector3(3.1f, Y(2) + 1.75f, -0.88f), "FICCT", 0f, 2.2f);
        Escudo(g, "Escudo_UAGRM", new Vector3(6.9f, Y(2) + 1.75f, -0.88f), "UAGRM", 0f, 2.2f);
        var lema = Texto3D("¡Transparente y Emprendedora!", new Vector3(5f, Y(2) + 0.45f, -0.9f), Quaternion.identity, 2f, mats["AzulMarino"].color, g);
        lema.rectTransform.sizeDelta = new Vector2(7.6f, 0.45f);
        lema.enableAutoSizing = true; lema.fontSizeMin = 0.3f; lema.fontSizeMax = 2f;
        var mod = Texto3D("MÓDULO 236 - FICCT", new Vector3(12f, Y(2) - 0.17f, -3.15f), Quaternion.identity, 4f, Color.white, g);
        mod.rectTransform.sizeDelta = new Vector2(10f, 0.34f);
        mod.enableAutoSizing = true; mod.fontSizeMin = 0.5f; mod.fontSizeMax = 4f;
        Caja("Letrero_Portico", new Vector3(6.9f, Y(2) - 0.35f, -3.13f), new Vector3(17.1f, Y(2), -3.11f), "AzulMarino", g, false);
        var fac = Texto3D("FACULTAD DE INGENIERÍA EN CIENCIAS DE LA COMPUTACIÓN Y TELECOMUNICACIONES - UAGRM", new Vector3(12f, Y(3) + 2.7f, -0.75f), Quaternion.identity, 2f, mats["AzulMarino"].color, g);
        fac.rectTransform.sizeDelta = new Vector2(16f, 0.4f);
        fac.enableAutoSizing = true; fac.fontSizeMin = 0.3f; fac.fontSizeMax = 2f;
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
        Caja("Puerta_Madera_Abierta", new Vector3(xMuro + lado * 0.1f, y, z - 0.025f), new Vector3(xMuro + lado * (0.1f + anchoHoja), y + 2.2f, z + 0.025f), "Madera", g);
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
            foreach (Vector2 s in Segmentos(ZPasillo + 0.1f, Largo - 0.1f, huecos, 0f))
                CajaCentro("Zocalo_Gris", new Vector3(xCara, y + 0.06f, (s.x + s.y) / 2f), new Vector3(0.03f, 0.12f, s.y - s.x), "Zocalo", d, false);
            foreach (Vector2 s in Segmentos(ZPasillo + 0.4f, Largo - 0.4f, huecos, 0.45f))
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
        foreach (float zc in new[] { ZPasillo + 0.3f, Largo - 0.3f })
            foreach (float xc in new[] { 10.3f, 13.7f })
                Tubo("Tuberia_Incendio", new Vector3(xc, y, zc), new Vector3(xc, y + 3.02f, zc), 0.1f, "TuberiaRoja", d);
        Tubo("Tuberia_Incendio_Cielo", new Vector3(13.7f, y + 2.95f, ZPasillo + 0.3f), new Vector3(13.7f, y + 2.95f, Largo - 0.3f), 0.1f, "TuberiaRoja", d);
    }


    static void Mobiliario(Transform g, Ambiente236 a, float y)
    {
        float x0 = a.oeste ? 0.8f : 15.2f, x1 = a.oeste ? 8.4f : 22.6f;   // deja libre 1.4 m junto a la puerta
        float z0 = a.z0 + 1.2f, z1 = a.z1 - 3.2f;
        float xPizarra = a.oeste ? 0.12f : Ancho - 0.12f;
        float zc = (a.z0 + a.z1) / 2f;
        if (a.tipo == "aula" || a.tipo == "lab")
        {
            CajaCentro("Pizarra_Blanca", new Vector3(xPizarra, y + 1.6f, zc), new Vector3(0.05f, 1.1f, 4f), "PizarraBlanca", g, false);
            CajaCentro("Aire_Split", new Vector3(a.oeste ? 9.75f : 14.25f, y + 2.6f, zc), new Vector3(0.22f, 0.3f, 1.0f), "AireAC", g, false);
        }
        switch (a.tipo)
        {
            case "aula":
            {
                // Piso 1 y 2: mobiliario azul y blanco. Piso 3: sillas y mesas individuales café.
                bool cafe = a.piso == 3;
                for (float x = x0 + 1.2f; x < x1 - 0.5f; x += 1.6f)
                    for (float z = z0; z < z1; z += 1.5f)
                    {
                        CajaCentro(cafe ? "Mesa_Individual_Cafe" : "Pupitre_Blanco", new Vector3(x, y + 0.72f, z), new Vector3(0.6f, 0.04f, 0.5f), cafe ? "MaderaCafe" : "MesaBlanca", g);
                        CajaCentro(cafe ? "Silla_Cafe" : "Asiento_Azul", new Vector3(x + (a.oeste ? 0.45f : -0.45f), y + 0.42f, z), new Vector3(0.4f, 0.42f, 0.4f), cafe ? "MaderaCafe" : "AsientoAzul", g);
                    }
                break;
            }
            case "lab":
            {
                // Laboratorio de cómputo con iMac: pie plateado, pantalla fina, teclado/mouse blancos,
                // mesas claras con patas grises, paredes blancas y escudo FICCT.
                float sg = a.oeste ? 1f : -1f;
                CajaCentro("Rack_Red", new Vector3(a.oeste ? 0.5f : Ancho - 0.5f, y + 1.0f, a.z0 + 0.7f), new Vector3(0.6f, 2.0f, 0.8f), "Rack", g);
                Escudo(g, "Escudo_FICCT_Lab", new Vector3(a.oeste ? 5f : 19f, y + 2.1f, a.z0 + 0.13f), "FICCT", 180f, 0.8f);
                for (float x = x0 + 1.5f; x < x1 - 0.5f; x += 2.4f)
                    for (float z = a.z0 + 4f; z < a.z1 - 4f; z += 4f)
                    {
                        CajaCentro("Mesa_Clara", new Vector3(x, y + 0.75f, z), new Vector3(0.8f, 0.05f, 3f), "MesaClara", g);
                        foreach (float dzp in new[] { -1.4f, 1.4f }) CajaCentro("Pata_Gris", new Vector3(x, y + 0.36f, z + dzp), new Vector3(0.7f, 0.72f, 0.05f), "Metal", g, false);
                        for (float dz = -1f; dz <= 1f; dz += 1f)
                        {
                            CajaCentro("iMac_Pantalla", new Vector3(x - sg * 0.2f, y + 1.12f, z + dz), new Vector3(0.012f, 0.34f, 0.56f), "PantallaMac", g, false);
                            CajaCentro("iMac_Carcasa", new Vector3(x - sg * 0.215f, y + 1.1f, z + dz), new Vector3(0.02f, 0.42f, 0.6f), "Plata", g, false);
                            CajaCentro("iMac_Pie", new Vector3(x - sg * 0.26f, y + 0.86f, z + dz), new Vector3(0.03f, 0.18f, 0.14f), "Plata", g, false);
                            CajaCentro("iMac_Base", new Vector3(x - sg * 0.22f, y + 0.78f, z + dz), new Vector3(0.18f, 0.01f, 0.16f), "Plata", g, false);
                            CajaCentro("Teclado_Blanco", new Vector3(x + sg * 0.12f, y + 0.785f, z + dz), new Vector3(0.13f, 0.015f, 0.38f), "TecladoBlanco", g, false);
                            CajaCentro("Mouse_Blanco", new Vector3(x + sg * 0.12f, y + 0.785f, z + dz + 0.28f), new Vector3(0.1f, 0.02f, 0.06f), "TecladoBlanco", g, false);
                            CajaCentro("Silla_Asiento", new Vector3(x + sg * 0.7f, y + 0.45f, z + dz), new Vector3(0.45f, 0.08f, 0.45f), "Silla", g, false);
                            CajaCentro("Silla_Respaldo", new Vector3(x + sg * 0.92f, y + 0.75f, z + dz), new Vector3(0.05f, 0.55f, 0.45f), "Silla", g, false);
                        }
                    }
                break;
            }
            case "oficina":
                CajaCentro("Escritorio", new Vector3((x0 + x1) / 2f, y + 0.75f, zc), new Vector3(1.6f, 0.05f, 2.8f), "MesaClara", g);
                CajaCentro("Estante", new Vector3(a.oeste ? 0.4f : 23.6f, y + 1f, a.z0 + 2f), new Vector3(0.5f, 2f, 2.5f), "Madera", g);
                for (int k = 0; k < 3; k++)
                    CajaCentro("Monitor_Sistemas", new Vector3((x0 + x1) / 2f, y + 1.0f, zc - 1f + k), new Vector3(0.05f, 0.35f, 0.5f), "Monitor", g, false);
                break;
            case "cajas":
                Caja("Meson_Cajas", new Vector3(14.3f, y, ZPasillo + 0.2f), new Vector3(23.8f, y + 1.0f, ZPasillo + 0.9f), "Madera", g);
                foreach (float x in new[] { 17f, 21f })
                {
                    CajaCentro("Monitor_Caja", new Vector3(x, y + 1.2f, ZPasillo + 0.6f), new Vector3(0.5f, 0.35f, 0.05f), "Monitor", g, false);
                    CajaCentro("Silla_Cajero", new Vector3(x, y + 0.5f, ZPasillo + 1.6f), new Vector3(0.5f, 0.08f, 0.5f), "Silla", g, false);
                }
                break;
            case "banos":
                Banos(g, a, y);
                break;
            case "vestibulo":
            {
                var t = Texto3D("SALIDA DE EMERGENCIA - CANCHA", new Vector3(23.85f, y + 2.0f, zc), Quaternion.Euler(0f, 90f, 0f), 1.5f, new Color(0.05f, 0.5f, 0.15f), g);
                t.rectTransform.sizeDelta = new Vector2(3.6f, 0.4f);
                t.enableAutoSizing = true; t.fontSizeMin = 0.2f; t.fontSizeMax = 1.5f;
                break;
            }
        }
    }

    // Baño al fondo del piso: azulejo blanco brillante, piso oscuro, cubículos metálicos gris claro,
    // mesón de granito con lavamanos y espejo, y ventana de celosía.
    static void Banos(Transform g, Ambiente236 a, float y)
    {
        float X(float u) => a.oeste ? u : Ancho - u;   // u = distancia desde el muro exterior
        Transform b = Grupo("Detalle_" + a.nombre, g);
        float z0 = a.z0, z1 = a.z1, zp = a.z1 - 3f;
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

    // Escalera de rampas en dos carriles (A junto a la fachada oeste, B junto al hall) con muro central
    // y amplias ventanas en la fachada. Pisos pares/PB: descanso en Z 12-14; impares: Z 22-24.
    static void Escalera()
    {
        Transform g = Grupo("Escalera_Principal");
        float xA0 = 0.1f, xA1 = 4.5f, xB0 = 5.5f, xB1 = 9.9f;
        for (int k = 0; k < Pisos - 1; k++)
        {
            bool carrilA = k % 2 == 0;
            float xa = carrilA ? xA0 : xB0, xb = carrilA ? xA1 : xB1;
            float zIni = carrilA ? 14f : 22f, zFin = carrilA ? 22f : 14f;
            Vector3 abajo = new Vector3((xa + xb) / 2f, Y(k), zIni);
            Vector3 arriba = new Vector3((xa + xb) / 2f, Y(k + 1), zFin);
            Vector3 dir = arriba - abajo;
            var rampa = Rampa("Rampa_" + NombrePiso[k] + "_a_" + NombrePiso[k + 1], abajo, arriba, xb - xa, "Terrazo", g);
            int peldanos = 22;
            for (int i = 0; i < peldanos; i++)
            {
                Vector3 pos = Vector3.Lerp(abajo, arriba, (i + 0.5f) / peldanos);
                CajaCentro("Peldano_Terrazo", pos + Vector3.up * 0.012f, new Vector3(xb - xa, 0.025f, 0.06f), "Nariz", g, false);
            }
            var linkGO = new GameObject("NavMeshLink_" + rampa.name);
            linkGO.transform.SetParent(g, false);
            var link = linkGO.AddComponent<NavMeshLink>();
            Vector3 horiz = new Vector3(0f, 0f, Mathf.Sign(dir.z));
            link.startPoint = abajo - horiz * 0.5f;      // sobre el descanso inferior (y = Y(k))
            link.endPoint = arriba + horiz * 0.5f;       // sobre el descanso superior (y = Y(k+1))
            link.width = 1.5f;
            link.bidirectional = true;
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
            Caja("Muro_Central", new Vector3(xA1, Y(k), 14f), new Vector3(xB0, Y(k + 1), 22f), "ParedBlanca", g);
        }
        Caja("Muro_Central_Remate", new Vector3(xA1, Y(Pisos - 1), 14f), new Vector3(xB0, Y(Pisos - 1) + 1.1f, 22f), "ParedBlanca", g);
        Caja("Barandal_Descanso", new Vector3(xA0, Y(Pisos - 1), 13.95f), new Vector3(xA1, Y(Pisos - 1) + 1.1f, 14.05f), "Barandal", g);
    }

    // Azotea plana de concreto con parapeto perimetral (bloque rectangular, sin techo de teja).
    static void Techo()
    {
        Transform g = Grupo("Azotea_Plana");
        float y = Y(Pisos);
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
        // Tanque de agua y condensadores de aire acondicionado.
        CajaCentro("Tanque_Agua", new Vector3(19f, y0 + 3.4f, 61f), new Vector3(2.2f, 2f, 2.2f), "Linea", g, false);
        for (int i = 0; i < 6; i++)
            CajaCentro("Condensador_AC", new Vector3(3f, y0 + 0.4f, 14f + i * 7f), new Vector3(0.9f, 0.8f, 0.9f), "Metal", g, false);
    }

    // Palabras de objetos de mobiliario: no se puede caminar encima (sin islas de NavMesh sobre mesas).
    static readonly string[] NoCaminable = { "Pupitre", "Asiento", "Mesa", "Silla", "Escritorio", "Estante", "Meson", "Mostrador",
        "Rack", "Division_Cubiculo", "Caseta", "Banca", "Macetero", "Tacho", "Carroceria", "Escenario_Auditorio", "Muro", "Machon",
        "Antepecho", "Dintel", "Baranda", "Barandal", "Columna", "Seto", "Puerta", "Cartel", "Relleno", "Tanque" };

    static NavMeshSurface HornearNavMesh()
    {
        var go = new GameObject("NavMesh_Surface");
        var s = go.AddComponent<NavMeshSurface>();
        s.collectObjects = CollectObjects.All;
        s.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        s.overrideVoxelSize = true; s.voxelSize = 0.1f;
        s.overrideTileSize = true; s.tileSize = 128;

        // Agente fino y sin saltos ni caídas: el NavMesh nunca conecta pisos a través de una losa
        // ni cruza muros de 20 cm; los pisos sólo se unen por las rampas de la escalera.
        NavMeshBuildSettings st = NavMesh.GetSettingsByID(s.agentTypeID);
        st.agentRadius = 0.35f; st.agentHeight = 1.9f; st.agentClimb = 0.35f; st.agentSlope = 35f;
        st.ledgeDropHeight = 0f; st.maxJumpAcrossDistance = 0f;
        st.overrideVoxelSize = true; st.voxelSize = 0.1f;
        st.overrideTileSize = true; st.tileSize = 128;
        st.minRegionArea = 1.5f;

        var marcas = new List<NavMeshBuildMarkup>();
        foreach (var col in raiz.GetComponentsInChildren<Collider>())
        {
            string n = col.gameObject.name;
            if (NoCaminable.Any(k => n.Contains(k)))
                marcas.Add(new NavMeshBuildMarkup { root = col.transform, overrideArea = true, area = 1, applyToChildren = true });
        }
        var fuentes = new List<NavMeshBuildSource>();
        var limites = new Bounds(new Vector3(20f, 10f, 30f), new Vector3(180f, 40f, 170f));
        NavMeshBuilder.CollectSources(limites, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, marcas, fuentes);
        fuentes.RemoveAll(f => f.component != null && f.component.GetComponent<Collider>() is Collider c && c.isTrigger);
        var datos = NavMeshBuilder.BuildNavMeshData(st, fuentes, limites, Vector3.zero, Quaternion.identity);
        datos.name = "NavMesh-Navegacion";
        if (!AssetDatabase.IsValidFolder("Assets/Scenes/Escenario")) AssetDatabase.CreateFolder("Assets/Scenes", "Escenario");
        AssetDatabase.DeleteAsset(RutaNavMesh);
        AssetDatabase.CreateAsset(datos, RutaNavMesh);
        s.navMeshData = datos;
        s.RemoveData(); s.AddData();
        Debug.Log("[FICCT] NavMesh horneado: fuentes=" + fuentes.Count + " no caminables=" + marcas.Count);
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
        Set(lim, "limites", new Bounds(new Vector3(15f, 12f, 30f), new Vector3(150f, 40f, 130f)));

        // Llamas en la vista y sonido de quemadura.
        var llamas = new GameObject("LlamasEnVista").AddComponent<ParticleSystem>();
        llamas.transform.SetParent(camGO.transform, false);
        llamas.transform.localPosition = new Vector3(0f, -0.6f, 0.6f);
        ConfigurarParticulas(llamas, new Color(1f, 0.45f, 0.05f), 0.25f, 40f, 1.5f, 0.6f, false);
        var sonido = j.AddComponent<AudioSource>();
        sonido.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Fuego.wav");
        sonido.loop = true; sonido.playOnAwake = false;

        var salud = j.AddComponent<SaludJugador>();
        Set(salud, "vidaMaxima", 250f);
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
    static ZonaHumo humoPasilloP2, humoPasilloP3, humoPasilloP4;

    static void CrearIncendio()
    {
        var g = new GameObject("Incendio").transform;
        // Foco inicial: Laboratorio de Cómputo 1 (Piso 4, laboratorios iMac) con dos fuegos grandes.
        Vector3 lab4 = CentroAmbiente(4, "Cómputo 1");
        var grande1 = NuevoFuego("Fuego_LabComputo1_A", lab4 + new Vector3(1.5f, 0f, -5f), false, 1.6f);
        var grande2 = NuevoFuego("Fuego_LabComputo1_B", lab4 + new Vector3(1.5f, 0f, 4f), false, 1.6f);
        var basurero = NuevoFuego("Fuego_Basurero_P1", new Vector3(11f, Y(1), 30f), true, 0.7f);
        var pasilloP2 = NuevoFuego("Fuego_Pasillo_P2", new Vector3(11f, Y(2), 40f), true, 0.8f);
        var aulaP3 = NuevoFuego("Fuego_Aula_236-33_P3", CentroAmbiente(3, "236-33") + new Vector3(2f, 0f, 0f), true, 0.8f);
        var labRedes = NuevoFuego("Fuego_LabRedes_P4", CentroAmbiente(4, "Redes") + new Vector3(2f, 0f, -4f), false, 1.4f);
        foreach (var f in new[] { grande1, grande2, basurero, pasilloP2, aulaP3, labRedes }) f.transform.SetParent(g, true);

        Bounds b4 = LimitesAmbiente(4, "Cómputo 1");
        var humoLab4 = NuevoHumo("Humo_LabComputo1_P4", b4.min, b4.max, 10f);
        humoPasilloP4 = NuevoHumo("Humo_Pasillo_P4", new Vector3(10f, Y(4), 24f), new Vector3(14f, Y(4) + 3f, 50f), 7f);
        Bounds br = LimitesAmbiente(4, "Redes");
        var humoLabRedes = NuevoHumo("Humo_LabRedes_P4", br.min, br.max, 9f);
        humoPasilloP3 = NuevoHumo("Humo_Pasillo_P3", new Vector3(10f, Y(3), 24f), new Vector3(14f, Y(3) + 3f, 48f), 6f);
        var humoEsc = NuevoHumo("Humo_Gradas", new Vector3(0f, Y(2), 12f), new Vector3(10f, Y(4) + 3f, 24f), 5f);
        humoPasilloP2 = NuevoHumo("Humo_Pasillo_P2", new Vector3(10f, Y(2), 30f), new Vector3(14f, Y(2) + 3f, 50f), 4f);
        foreach (var h in new[] { humoLab4, humoPasilloP4, humoLabRedes, humoPasilloP3, humoEsc, humoPasilloP2 }) h.transform.SetParent(g, true);

        propagador = g.gameObject.AddComponent<PropagadorIncendio>();
        SetArray(propagador, "fuegosIniciales", new[] { grande1, basurero });
        SetArray(propagador, "humosIniciales", new[] { humoLab4 });
        var so = new SerializedObject(propagador);
        var etapas = so.FindProperty("etapas");
        var datos = new (string nombre, float t, Fuego[] f, ZonaHumo[] h)[]
        {
            ("Lab. de Cómputo 1 completo y pasillo del Piso 4", 20f, new[] { grande2 }, new[] { humoPasilloP4 }),
            ("Lab. de Redes (Piso 4) y pasillo del Piso 2", 40f, new[] { labRedes, pasilloP2 }, new[] { humoLabRedes }),
            ("Humo en las gradas y en el pasillo del Piso 3", 60f, new Fuego[0], new[] { humoPasilloP3, humoEsc }),
            ("Aula 236-33 (Piso 3) y pasillo del Piso 2", 85f, new[] { aulaP3 }, new[] { humoPasilloP2 }),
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

    static BloqueoRuta CrearBloqueo(Transform salidaBloqueada)
    {
        // Escombros y fuego bloquean la salida trasera (fondo del pasillo de PB); quedan libres
        // la entrada principal (puentecito) y la salida de emergencia lateral hacia la cancha.
        var go = new GameObject("BloqueoRuta_SalidaTrasera");
        go.transform.position = new Vector3(12f, Y(0), 65.2f);
        var obst = go.AddComponent<NavMeshObstacle>();
        obst.shape = NavMeshObstacleShape.Box;
        obst.center = new Vector3(0f, 1.5f, 0f);
        obst.size = new Vector3(3.8f, 3f, 1.4f);
        obst.carving = true;
        obst.carveOnlyStationary = false;
        var escombros = new GameObject("Escombros");
        escombros.transform.SetParent(go.transform, false);
        for (int i = 0; i < 7; i++)
        {
            var e = CajaCentro("Escombro", go.transform.position + new Vector3(Random.Range(-1.5f, 1.5f), 0.4f + i * 0.12f, Random.Range(-0.4f, 0.4f)), new Vector3(Random.Range(0.6f, 1.4f), Random.Range(0.3f, 0.9f), Random.Range(0.4f, 0.8f)), "Escombros", escombros.transform);
            e.transform.rotation = Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(0f, 180f), Random.Range(-25f, 25f));
        }
        Caja("Muro_Escombros", new Vector3(10.1f, Y(0), 64.6f), new Vector3(13.9f, Y(0) + 2.5f, 65.9f), "Escombros", escombros.transform).GetComponent<Renderer>().enabled = false;
        var fuego = NuevoFuego("Fuego_Bloqueo", go.transform.position + new Vector3(0f, 0f, -0.2f), false, 1.1f);
        fuego.transform.SetParent(go.transform, true);
        var b = go.AddComponent<BloqueoRuta>();
        SetArray(b, "objetosBloqueo", new[] { escombros });
        Set(b, "obstaculo", obst);
        SetArray(b, "fuegosBloqueo", new[] { fuego });
        Set(b, "salidaBloqueada", salidaBloqueada);
        Set(b, "segundosTrasEmergencia", 35f);
        bloqueoActual = b;
        return b;
    }
    static BloqueoRuta bloqueoActual;

    // ------------------------------------------------------------------ misiones
    static void CrearMisiones(GameObject jugador)
    {
        var g = new GameObject("Misiones").transform;
        // Pulsador de alarma: Piso 1, al inicio del pasillo de aulas (junto al hall de gradas).
        var pulsador = CajaCentro("PulsadorAlarma_P1", new Vector3(10.15f, Y(1) + 1.3f, 26f), new Vector3(0.12f, 0.3f, 0.25f), "Rojo", g);
        Texto3D("ALARMA", new Vector3(10.25f, Y(1) + 1.6f, 26f), Quaternion.Euler(0f, -90f, 0f), 1.5f, Color.red, g);
        var p = pulsador.AddComponent<PulsadorAlarma>();
        Set(p, "boton", pulsador.GetComponent<Renderer>());

        // Puerta cortahumo en el acceso del Laboratorio de Cómputo 1 (Piso 4): cerrada evita que el humo
        // del laboratorio invada el pasillo. Abre hacia el laboratorio, no forma parte del NavMesh y el
        // laboratorio tiene otra puerta, así que no bloquea la evacuación.
        var bisagra = new GameObject("PuertaCortahumo_LabComputo1_P4");
        bisagra.transform.SetParent(g, false);
        float zPuerta = 41f - 2f;
        bisagra.transform.position = new Vector3(10f, Y(4), zPuerta - AnchoPuerta / 2f);
        var hoja = CajaCentro("Hoja_Cortafuego", Vector3.zero, new Vector3(0.08f, 2.2f, AnchoPuerta), "Rojo", bisagra.transform);
        hoja.transform.localPosition = new Vector3(0f, 1.1f, AnchoPuerta / 2f);
        var pc = bisagra.AddComponent<PuertaCortahumo>();
        Set(pc, "hoja", bisagra.transform);
        Set(pc, "anguloAbierta", -95f);
        SetArray(pc, "zonasContenidas", new[] { humoPasilloP4 });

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

        // 5 extintores (uno por piso) junto a los muros con su letrero EXTINTOR. Con E se cambia
        // el extintor vacío por uno lleno.
        CrearExtintor(g, "Extintor_PB", new Vector3(13.6f, Y(0) + 0.6f, 41f), 90f, new Vector3(13.85f, Y(0) + 1.6f, 41f));
        CrearExtintor(g, "Extintor_Piso1", new Vector3(13.6f, Y(1) + 0.6f, 41f), 90f, new Vector3(13.85f, Y(1) + 1.6f, 41f));
        CrearExtintor(g, "Extintor_Piso2", new Vector3(13.6f, Y(2) + 0.6f, 41f), 90f, new Vector3(13.85f, Y(2) + 1.6f, 41f));
        CrearExtintor(g, "Extintor_Piso3_OficinaDecano", new Vector3(20.5f, Y(3) + 0.6f, 12.4f), 180f, new Vector3(20.5f, Y(3) + 1.6f, 12.15f));
        CrearExtintor(g, "Extintor_Piso4_Laboratorios", new Vector3(13.6f, Y(4) + 0.6f, 47f), 90f, new Vector3(13.85f, Y(4) + 1.6f, 47f));
    }

    static void CrearExtintor(Transform g, string nombre, Vector3 pos, float rotLetrero, Vector3 posLetrero)
    {
        var ext = new GameObject(nombre);
        ext.transform.SetParent(g, false);
        ext.transform.position = pos;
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
        Texto3D("EXTINTOR", posLetrero, Quaternion.Euler(0f, rotLetrero, 0f), 1.5f, Color.red, g);
    }

    // ------------------------------------------------------------------ personas
    static GameObject Pieza(string n, PrimitiveType tipo, Transform padre, Vector3 pos, Vector3 esc, string mat, float rotZ = 0f, float rotX = 0f)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = n;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localScale = esc;
        go.transform.localRotation = Quaternion.Euler(rotX, 0f, rotZ);
        go.GetComponent<Renderer>().sharedMaterial = mats[mat];
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static Transform Pivote(string n, Transform padre, Vector3 pos, float rotZ = 0f)
    {
        var t = new GameObject(n).transform;
        t.SetParent(padre, false);
        t.localPosition = pos;
        t.localRotation = Quaternion.Euler(0f, 0f, rotZ);
        return t;
    }

    // Personaje caricatura (estilo chibi/juguete) de ~1.70 m con los pies en y = 0 local:
    // cabeza grande, ojos ovalados, 4 expresiones, brazos y piernas animados. Según el tipo viste:
    // Estudiante (polera de color + short/jean), Auxiliar de laboratorio (igual + cordón con credencial),
    // Docente (camisa, corbata y pantalón formal en distintas combinaciones), Limpieza (overol amarillo)
    // o el Decano Miguel Peinado (camisa gris-celeste a cuadritos, cuello blanco, pantalón oscuro y Rolex).
    static GameObject NuevaPersona(string nombre, Vector3 pos, int color, out Transform cuerpo, TipoPersonaje tipo = TipoPersonaje.Estudiante)
    {
        var go = new GameObject(nombre);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, (color * 47) % 360, 0f);
        var ag = go.AddComponent<NavMeshAgent>();
        ag.radius = 0.35f; ag.height = 1.8f; ag.baseOffset = 0f; ag.acceleration = 10f; ag.angularSpeed = 360f; ag.stoppingDistance = 0.3f;
        var col = go.AddComponent<CapsuleCollider>();   // para el rayo de interacción [E]
        col.center = new Vector3(0f, 0.85f, 0f); col.height = 1.7f; col.radius = 0.3f;

        bool decano = tipo == TipoPersonaje.Decano, docente = tipo == TipoPersonaje.Docente, limpieza = tipo == TipoPersonaje.Limpieza;
        string polera = "Polera" + (color % 12), piel = "PielToon" + ((color * 7 + 1) % 4), pantalon = "Pantalon" + (color % 3);
        string zapato = "Zapato", brazoMat = null, ceja = "Ceja";
        int expresion = color % 4;
        if (docente) { polera = "CamisaDocente" + (color % 4); pantalon = "PantalonFormal" + ((color / 4 + color) % 4); zapato = "ZapatoNegro"; brazoMat = polera; if (expresion == 2) expresion = 3; }
        if (limpieza) { polera = "OverolAmarillo"; pantalon = "OverolAmarillo"; zapato = "Cinturon"; }
        if (decano) { polera = "CamisaDecano"; pantalon = "PantalonDecano"; piel = "PielDecano"; zapato = "ZapatoNegro"; ceja = "CejaNegra"; expresion = 3; }
        if (brazoMat == null) brazoMat = piel;
        float anchoTorso = decano ? 0.5f : 0.44f, fondoTorso = decano ? 0.36f : 0.32f, hombro = decano ? 0.28f : 0.25f;
        float zPecho = fondoTorso / 2f;

        Transform c = Pivote("Cuerpo", go.transform, Vector3.zero);
        var piernas = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float sx = i == 0 ? -1f : 1f;
            Transform pv = Pivote(i == 0 ? "Pierna_Izq" : "Pierna_Der", c, new Vector3(sx * 0.1f, 0.56f, 0f));
            Pieza("Pierna", PrimitiveType.Capsule, pv, new Vector3(0f, -0.25f, 0f), new Vector3(0.15f, 0.25f, 0.15f), pantalon);
            Pieza("Pie", PrimitiveType.Sphere, pv, new Vector3(0f, -0.51f, 0.05f), new Vector3(0.16f, 0.1f, 0.26f), zapato);
            if (limpieza) Pieza("Bota", PrimitiveType.Cylinder, pv, new Vector3(0f, -0.43f, 0f), new Vector3(0.17f, 0.06f, 0.17f), "Cinturon");
            piernas[i] = pv;
        }
        Pieza("Short", PrimitiveType.Capsule, c, new Vector3(0f, 0.62f, 0f), new Vector3(decano ? 0.42f : 0.38f, 0.1f, decano ? 0.31f : 0.28f), pantalon);
        Pieza("Polera", PrimitiveType.Capsule, c, new Vector3(0f, 0.9f, 0f), new Vector3(anchoTorso, decano ? 0.31f : 0.3f, fondoTorso), polera);
        Pieza("Cuello_Polera", PrimitiveType.Cylinder, c, new Vector3(0f, 1.17f, 0f), new Vector3(0.18f, 0.02f, 0.18f), decano ? "CuelloBlanco" : polera);
        Pieza("Cuello", PrimitiveType.Cylinder, c, new Vector3(0f, 1.2f, 0f), new Vector3(0.12f, 0.04f, 0.12f), piel);
        var brazos = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float sx = i == 0 ? -1f : 1f;
            Transform pv = Pivote(i == 0 ? "Brazo_Izq" : "Brazo_Der", c, new Vector3(sx * hombro, 1.1f, 0f), sx * 12f);
            Pieza("Manga", PrimitiveType.Sphere, pv, new Vector3(0f, -0.06f, 0f), new Vector3(0.17f, 0.17f, 0.17f), polera);
            Pieza("Brazo", PrimitiveType.Capsule, pv, new Vector3(0f, -0.22f, 0f), new Vector3(0.11f, 0.2f, 0.11f), brazoMat);
            Pieza("Mano", PrimitiveType.Sphere, pv, new Vector3(0f, -0.44f, 0f), new Vector3(0.12f, 0.12f, 0.12f), piel);
            if (docente) Pieza("Puno_Camisa", PrimitiveType.Cylinder, pv, new Vector3(0f, -0.37f, 0f), new Vector3(0.125f, 0.02f, 0.125f), "CuelloBlanco");
            brazos[i] = pv;
        }

        // ---- Vestimenta según el tipo ----
        switch (tipo)
        {
            case TipoPersonaje.AuxiliarLaboratorio:
            {
                // Cordón (lanyard) en V sobre el pecho y credencial blanca con franja azul.
                string cord = "Lanyard" + (color % 2);
                Pieza("Lanyard_Izq", PrimitiveType.Cube, c, new Vector3(-0.05f, 1.05f, zPecho + 0.012f), new Vector3(0.025f, 0.2f, 0.01f), cord, -18f, -8f);
                Pieza("Lanyard_Der", PrimitiveType.Cube, c, new Vector3(0.05f, 1.05f, zPecho + 0.012f), new Vector3(0.025f, 0.2f, 0.01f), cord, 18f, -8f);
                Pieza("Lanyard_Nuca", PrimitiveType.Cylinder, c, new Vector3(0f, 1.165f, -0.01f), new Vector3(0.2f, 0.012f, 0.2f), cord);
                Pieza("Credencial", PrimitiveType.Cube, c, new Vector3(0f, 0.88f, zPecho + 0.016f), new Vector3(0.12f, 0.15f, 0.012f), "Credencial");
                Pieza("Credencial_Franja", PrimitiveType.Cube, c, new Vector3(0f, 0.93f, zPecho + 0.024f), new Vector3(0.12f, 0.035f, 0.006f), "CredencialAzul");
                Pieza("Credencial_Foto", PrimitiveType.Cube, c, new Vector3(-0.03f, 0.865f, zPecho + 0.024f), new Vector3(0.035f, 0.045f, 0.006f), "PlacaAzul");
                break;
            }
            case TipoPersonaje.Docente:
            {
                string corb = "Corbata" + ((color + 1) % 4);
                Pieza("Cuello_Camisa_Izq", PrimitiveType.Cube, c, new Vector3(-0.045f, 1.165f, 0.11f), new Vector3(0.08f, 0.045f, 0.02f), polera, 28f);
                Pieza("Cuello_Camisa_Der", PrimitiveType.Cube, c, new Vector3(0.045f, 1.165f, 0.11f), new Vector3(0.08f, 0.045f, 0.02f), polera, -28f);
                Pieza("Corbata_Nudo", PrimitiveType.Cube, c, new Vector3(0f, 1.13f, zPecho - 0.01f), new Vector3(0.05f, 0.045f, 0.025f), corb, 0f, -20f);
                Pieza("Corbata_Tira", PrimitiveType.Cube, c, new Vector3(0f, 0.98f, zPecho + 0.008f), new Vector3(0.055f, 0.24f, 0.012f), corb);
                Pieza("Corbata_Punta", PrimitiveType.Cube, c, new Vector3(0f, 0.86f, zPecho + 0.006f), new Vector3(0.04f, 0.04f, 0.012f), corb, 45f);
                Pieza("Cinturon", PrimitiveType.Cylinder, c, new Vector3(0f, 0.7f, 0f), new Vector3(0.4f, 0.022f, 0.3f), "Cinturon");
                break;
            }
            case TipoPersonaje.Limpieza:
            {
                // Overol amarillo completo: pechera, tirantes, bolsillo y cinturón oscuro.
                Pieza("Overol_Pechera", PrimitiveType.Cube, c, new Vector3(0f, 0.95f, zPecho + 0.004f), new Vector3(0.24f, 0.22f, 0.012f), "OverolAmarilloOscuro");
                Pieza("Overol_Bolsillo", PrimitiveType.Cube, c, new Vector3(0f, 0.93f, zPecho + 0.012f), new Vector3(0.12f, 0.08f, 0.008f), "OverolAmarillo");
                foreach (float sx in new[] { -1f, 1f })
                {
                    Pieza("Overol_Tirante", PrimitiveType.Cube, c, new Vector3(sx * 0.1f, 1.08f, zPecho - 0.02f), new Vector3(0.035f, 0.16f, 0.012f), "OverolAmarilloOscuro", 0f, -25f);
                    Pieza("Overol_Hebilla", PrimitiveType.Cube, c, new Vector3(sx * 0.1f, 1.03f, zPecho + 0.012f), new Vector3(0.03f, 0.03f, 0.008f), "Metal");
                }
                Pieza("Cinturon", PrimitiveType.Cylinder, c, new Vector3(0f, 0.72f, 0f), new Vector3(0.46f, 0.025f, 0.34f), "Cinturon");
                break;
            }
            case TipoPersonaje.Decano:
            {
                // Camisa manga corta con cuello blanco, franja de botones oscuros y bolsillo izquierdo.
                Pieza("Cuello_Camisa_Izq", PrimitiveType.Cube, c, new Vector3(-0.05f, 1.17f, 0.12f), new Vector3(0.09f, 0.05f, 0.022f), "CuelloBlanco", 28f);
                Pieza("Cuello_Camisa_Der", PrimitiveType.Cube, c, new Vector3(0.05f, 1.17f, 0.12f), new Vector3(0.09f, 0.05f, 0.022f), "CuelloBlanco", -28f);
                Pieza("Franja_Botones", PrimitiveType.Cube, c, new Vector3(0f, 0.95f, zPecho + 0.004f), new Vector3(0.04f, 0.36f, 0.01f), "CamisaDecanoBolsillo");
                for (int k = 0; k < 5; k++)
                    Pieza("Boton", PrimitiveType.Sphere, c, new Vector3(0f, 1.1f - k * 0.075f, zPecho + 0.012f), new Vector3(0.022f, 0.022f, 0.01f), "BotonOscuro");
                Pieza("Bolsillo_Pecho", PrimitiveType.Cube, c, new Vector3(-0.11f, 1.0f, zPecho - 0.002f), new Vector3(0.09f, 0.08f, 0.012f), "CamisaDecanoBolsillo");
                Pieza("Cinturon", PrimitiveType.Cylinder, c, new Vector3(0f, 0.7f, 0f), new Vector3(0.44f, 0.022f, 0.33f), "Cinturon");
                Pieza("Hebilla", PrimitiveType.Cube, c, new Vector3(0f, 0.7f, 0.165f), new Vector3(0.05f, 0.035f, 0.01f), "RolexAcero");
                // ROLEX en la muñeca izquierda (hijo del brazo para que se mueva con él): brazalete
                // bicolor acero/oro, caja y bisel dorados, esfera verde esmeralda, agujas, índice y corona.
                Transform b = brazos[0];
                Transform rolex = Pivote("Reloj_Rolex", b, new Vector3(0f, -0.365f, 0f));
                Pieza("Rolex_Brazalete", PrimitiveType.Cylinder, rolex, Vector3.zero, new Vector3(0.13f, 0.024f, 0.13f), "RolexAcero");
                Pieza("Rolex_Eslabon_Oro", PrimitiveType.Cylinder, rolex, Vector3.zero, new Vector3(0.135f, 0.01f, 0.135f), "RolexOro");
                Pieza("Rolex_Caja", PrimitiveType.Cylinder, rolex, new Vector3(0f, 0f, 0.062f), new Vector3(0.1f, 0.014f, 0.1f), "RolexOro", 0f, 90f);
                Pieza("Rolex_Bisel", PrimitiveType.Cylinder, rolex, new Vector3(0f, 0f, 0.078f), new Vector3(0.104f, 0.005f, 0.104f), "RolexOro", 0f, 90f);
                Pieza("Rolex_Esfera", PrimitiveType.Cylinder, rolex, new Vector3(0f, 0f, 0.0815f), new Vector3(0.078f, 0.003f, 0.078f), "RolexEsfera", 0f, 90f);
                Pieza("Rolex_Aguja_Min", PrimitiveType.Cube, rolex, new Vector3(0f, 0.013f, 0.0855f), new Vector3(0.005f, 0.03f, 0.003f), "RolexOro");
                Pieza("Rolex_Aguja_Hora", PrimitiveType.Cube, rolex, new Vector3(0.008f, -0.004f, 0.0855f), new Vector3(0.005f, 0.022f, 0.003f), "RolexOro", 60f);
                Pieza("Rolex_Corona_Indice", PrimitiveType.Cube, rolex, new Vector3(0f, 0.032f, 0.0855f), new Vector3(0.014f, 0.008f, 0.003f), "RolexOro");
                Pieza("Rolex_Corona_Lateral", PrimitiveType.Cylinder, rolex, new Vector3(0.056f, 0f, 0.062f), new Vector3(0.018f, 0.008f, 0.018f), "RolexOro", 90f);
                break;
            }
        }

        // Cabeza grande con cara mirando a +Z.
        Transform cab = Pivote("Cabeza", c, new Vector3(0f, 1.22f, 0f));
        Pieza("Craneo", PrimitiveType.Sphere, cab, new Vector3(0f, 0.21f, 0f), decano ? new Vector3(0.6f, 0.52f, 0.53f) : new Vector3(0.56f, 0.52f, 0.52f), piel);
        if (decano)
        {
            // Cabello negro corto, ligeramente ondulado: casquete + ondas arriba + laterales + nuca.
            Pieza("Cabello_Casquete", PrimitiveType.Sphere, cab, new Vector3(0f, 0.38f, -0.04f), new Vector3(0.62f, 0.26f, 0.53f), "Cabello");
            float[,] ondas = { { -0.17f, 0.47f, 0.1f }, { -0.06f, 0.49f, 0.13f }, { 0.06f, 0.49f, 0.12f }, { 0.17f, 0.47f, 0.09f }, { -0.12f, 0.5f, -0.04f }, { 0.0f, 0.51f, -0.02f }, { 0.12f, 0.5f, -0.05f }, { -0.06f, 0.48f, -0.16f }, { 0.07f, 0.48f, -0.16f } };
            for (int k = 0; k < ondas.GetLength(0); k++)
                Pieza("Cabello_Onda", PrimitiveType.Sphere, cab, new Vector3(ondas[k, 0], ondas[k, 1], ondas[k, 2]), new Vector3(0.17f, 0.11f, 0.16f), "Cabello");
            foreach (float sx in new[] { -1f, 1f })
            {
                Pieza("Cabello_Lateral", PrimitiveType.Sphere, cab, new Vector3(sx * 0.282f, 0.29f, -0.04f), new Vector3(0.06f, 0.17f, 0.32f), "Cabello");
                Pieza("Oreja", PrimitiveType.Sphere, cab, new Vector3(sx * 0.3f, 0.2f, -0.01f), new Vector3(0.05f, 0.1f, 0.07f), piel);
            }
            Pieza("Cabello_Nuca", PrimitiveType.Sphere, cab, new Vector3(0f, 0.28f, -0.2f), new Vector3(0.5f, 0.28f, 0.16f), "Cabello");
            Pieza("Nariz", PrimitiveType.Sphere, cab, new Vector3(0f, 0.18f, 0.255f), new Vector3(0.06f, 0.06f, 0.05f), piel);
        }
        else if (limpieza)
        {
            Pieza("Gorra", PrimitiveType.Sphere, cab, new Vector3(0f, 0.43f, -0.01f), new Vector3(0.58f, 0.22f, 0.54f), "OverolAmarillo");
            Pieza("Visera", PrimitiveType.Cube, cab, new Vector3(0f, 0.38f, 0.27f), new Vector3(0.32f, 0.02f, 0.16f), "OverolAmarilloOscuro");
        }
        else if (docente)
        {
            string pelo = color % 3 == 0 ? "CabelloCafe" : "Cabello";
            Pieza("Cabello_Casquete", PrimitiveType.Sphere, cab, new Vector3(0f, 0.38f, -0.05f), new Vector3(0.58f, 0.25f, 0.5f), pelo);
            Pieza("Cabello_Raya", PrimitiveType.Sphere, cab, new Vector3(-0.08f, 0.46f, 0.08f), new Vector3(0.3f, 0.1f, 0.2f), pelo, -10f);
            Pieza("Cabello_Nuca", PrimitiveType.Sphere, cab, new Vector3(0f, 0.27f, -0.19f), new Vector3(0.48f, 0.26f, 0.15f), pelo);
        }
        float yo = 0.24f, ze = 0.235f;
        foreach (float sx in new[] { -1f, 1f })
        {
            Pieza("Ojo", PrimitiveType.Sphere, cab, new Vector3(sx * 0.1f, yo, ze), expresion == 1 ? new Vector3(0.08f, 0.13f, 0.04f) : new Vector3(0.065f, 0.11f, 0.04f), "Ojo");
            Pieza("Brillo_Ojo", PrimitiveType.Sphere, cab, new Vector3(sx * 0.1f + 0.012f, yo + 0.025f, ze + 0.02f), new Vector3(0.022f, 0.022f, 0.01f), "Zapato");
            float rotCeja = expresion == 2 ? -sx * 22f : expresion == 1 ? sx * 8f : 0f;
            float yCeja = expresion == 1 ? yo + 0.12f : yo + 0.095f;
            if (decano) Pieza("Ceja", PrimitiveType.Cube, cab, new Vector3(sx * 0.1f, yCeja, ze - 0.003f), new Vector3(0.1f, 0.026f, 0.022f), ceja, -sx * 5f);
            else if (expresion != 0) Pieza("Ceja", PrimitiveType.Cube, cab, new Vector3(sx * 0.1f, yCeja, ze - 0.005f), new Vector3(0.08f, 0.016f, 0.02f), ceja, rotCeja);
            if (!decano && (expresion == 0 || expresion == 3)) Pieza("Mejilla", PrimitiveType.Sphere, cab, new Vector3(sx * 0.17f, yo - 0.08f, 0.2f), new Vector3(0.07f, 0.04f, 0.03f), "Mejilla");
        }
        float yb = yo - 0.11f;
        if (decano)
        {
            // Expresión serena y distinguida: boca recta con leve sonrisa en las comisuras.
            Pieza("Boca", PrimitiveType.Cube, cab, new Vector3(0f, yb - 0.01f, ze - 0.01f), new Vector3(0.09f, 0.016f, 0.02f), "Boca");
            Pieza("Boca", PrimitiveType.Cube, cab, new Vector3(-0.052f, yb - 0.004f, ze - 0.012f), new Vector3(0.025f, 0.014f, 0.02f), "Boca", -20f);
            Pieza("Boca", PrimitiveType.Cube, cab, new Vector3(0.052f, yb - 0.004f, ze - 0.012f), new Vector3(0.025f, 0.014f, 0.02f), "Boca", 20f);
        }
        else switch (expresion)
        {
            case 0:
                Pieza("Boca", PrimitiveType.Cube, cab, new Vector3(0f, yb - 0.012f, ze - 0.01f), new Vector3(0.06f, 0.018f, 0.02f), "Boca");
                Pieza("Boca", PrimitiveType.Cube, cab, new Vector3(-0.04f, yb, ze - 0.012f), new Vector3(0.035f, 0.018f, 0.02f), "Boca", -30f);
                Pieza("Boca", PrimitiveType.Cube, cab, new Vector3(0.04f, yb, ze - 0.012f), new Vector3(0.035f, 0.018f, 0.02f), "Boca", 30f);
                break;
            case 1:
                Pieza("Boca", PrimitiveType.Sphere, cab, new Vector3(0f, yb - 0.01f, ze - 0.005f), new Vector3(0.06f, 0.07f, 0.03f), "Boca");
                break;
            case 2:
                Pieza("Boca", PrimitiveType.Cube, cab, new Vector3(0f, yb, ze - 0.01f), new Vector3(0.07f, 0.016f, 0.02f), "Boca", 10f);
                break;
            default:
                Pieza("Boca", PrimitiveType.Cube, cab, new Vector3(0f, yb, ze - 0.01f), new Vector3(0.08f, 0.016f, 0.02f), "Boca");
                break;
        }
        var anim = go.AddComponent<AnimacionPersona>();
        Set(anim, "cuerpo", c);
        Set(anim, "brazoIzq", brazos[0]); Set(anim, "brazoDer", brazos[1]);
        Set(anim, "piernaIzq", piernas[0]); Set(anim, "piernaDer", piernas[1]);
        Set(anim, "cabeza", cab);
        cuerpo = c;
        return go;
    }

    // Tipo de cada una de las 24 personas que evacúan: mayoría estudiantes, 4 docentes,
    // 4 auxiliares de laboratorio con credencial y 3 del personal de limpieza.
    static TipoPersonaje TipoNPC(int n)
    {
        if (n == 5 || n == 14 || n == 22) return TipoPersonaje.Limpieza;
        if (n % 6 == 1) return TipoPersonaje.Docente;
        if (n % 6 == 3) return TipoPersonaje.AuxiliarLaboratorio;
        return TipoPersonaje.Estudiante;
    }

    // Cartel flotante con nombre y puntos (mira siempre a la cámara desde PersonaAtrapada).
    static Transform Cartel(Transform padre, string texto, bool dorado)
    {
        var t = new GameObject("Cartel_Puntaje").transform;
        t.SetParent(padre, false);
        t.localPosition = new Vector3(0f, dorado ? 2.75f : 2.65f, 0f);
        float ancho = dorado ? 2.9f : 2.2f;
        var fondo = CajaCentro("Cartel_Fondo", Vector3.zero, new Vector3(ancho, dorado ? 0.5f : 0.34f, 0.02f), dorado ? "CartelDorado" : "CartelOscuro", t, false);
        fondo.transform.localPosition = new Vector3(0f, 0f, 0.02f);
        var tx = Texto3D(texto, Vector3.zero, Quaternion.identity, dorado ? 2.4f : 1.6f, dorado ? new Color(1f, 0.84f, 0.1f) : new Color(1f, 0.75f, 0.35f), t);
        tx.transform.localPosition = Vector3.zero; tx.transform.localRotation = Quaternion.identity;
        tx.rectTransform.sizeDelta = new Vector2(ancho - 0.1f, dorado ? 0.46f : 0.32f);
        tx.enableAutoSizing = true; tx.fontSizeMin = 0.2f; tx.fontSizeMax = dorado ? 2.4f : 1.6f; tx.fontStyle = FontStyles.Bold;
        tx.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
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
        for (int piso = 0; piso < Pisos; piso++)
        {
            var amb = Distribucion(piso).Where(a => a.tipo != "banos").ToList();
            var puntos = new List<Transform>();
            var pg = new GameObject("Patrulla_" + NombrePiso[piso]).transform;
            pg.SetParent(g, false);
            foreach (var a in amb) puntos.Add(Punto("P_" + a.nombre, new Vector3(a.oeste ? (a.tipo == "aula" ? 9f : 6f) : (a.tipo == "aula" ? 15f : 18f), Y(piso), a.z1 - 2f), pg));
            for (float z = 27f; z < 64f; z += 12f) puntos.Add(Punto("P_Pasillo", new Vector3(12f, Y(piso), z), pg));
            puntos.Add(Punto("P_Hall", new Vector3(17f, Y(piso), 18f), pg));
            int nPiso = piso < 4 ? 5 : 4;   // 24 personas evacuando en total

            for (int i = 0; i < nPiso; i++)
            {
                var a = amb[(i * 2 + piso) % amb.Count];
                Vector3 pos = new Vector3(a.oeste ? 8.8f : 15.2f, Y(piso), Mathf.Lerp(a.z0 + 1f, a.z1 - 1f, (float)rnd.NextDouble()));
                if (i >= 3) pos = new Vector3(11.5f + (float)rnd.NextDouble(), Y(piso), 27f + (float)rnd.NextDouble() * 34f);
                TipoPersonaje tipoNpc = TipoNPC(n);
                var go = NuevaPersona("Persona_" + NombrePiso[piso] + "_" + (i + 1) + "_" + tipoNpc, pos, n, out Transform cuerpo, tipoNpc);
                go.transform.SetParent(g, true);
                var pe = go.AddComponent<PersonaEvacuando>();
                bool desorientada = (piso == 2 && i == 1) || (piso == 4 && i == 3);
                Set(pe, "puntoEncuentro", encuentro);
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
        // 7 rescatables de los 5 tipos, en zonas libres del NavMesh. Mínimo 3 para ganar; rescatar a todos da el máximo.
        var datos = new (string id, Vector3 pos, string nombre, TipoPersonaje tipo, string ubicacion, int color)[]
        {
            ("Decano_OficinaDecano_Piso3", new Vector3(PosDecanoLocal.x, Y(3), PosDecanoLocal.z), "Decano Miguel Peinado (atrapado en la Oficina Decano del Piso 3)", TipoPersonaje.Decano, "Oficina Decano, Piso 3", 3),
            ("Docente_Rosa_LabComputo1_Piso4", new Vector3(3.6f, Y(4), 30f), "Docente Rosa (intoxicada por humo, Lab. de Cómputo 1 del Piso 4)", TipoPersonaje.Docente, "Lab. de Cómputo 1, Piso 4", 26),
            ("Docente_Carlos_SalaDocentes_PB", new Vector3(15.6f, Y(0), 4.5f), "Docente Carlos (desmayado en la Sala de Docentes, Planta Baja)", TipoPersonaje.Docente, "Sala de Docentes, Planta Baja", 7),
            ("Auxiliar_Mateo_LabComputo2_Piso4", new Vector3(3.6f, Y(4), 47f), "Auxiliar Mateo (atrapado en el Lab. de Cómputo 2 del Piso 4)", TipoPersonaje.AuxiliarLaboratorio, "Lab. de Cómputo 2, Piso 4", 9),
            ("Limpieza_Jorge_BanoHombres_Piso1", new Vector3(5.5f, Y(1), 62f), "Sr. Jorge (limpieza, resbaló en el baño de hombres del Piso 1)", TipoPersonaje.Limpieza, "Baño de hombres, Piso 1", 5),
            ("Estudiante_Luis_Aula236-25", new Vector3(23.0f, Y(2), 41f), "Luis (atrapado bajo un estante, Aula 236-25 del Piso 2)", TipoPersonaje.Estudiante, "Aula 236-25, Piso 2", 27),
            ("Estudiante_Ana_BanoMujeres_Piso1", new Vector3(18.5f, Y(1), 62f), "Ana (tobillo lesionado en el baño de mujeres del Piso 1)", TipoPersonaje.Estudiante, "Baño de mujeres, Piso 1", 25),
        };
        foreach (var d in datos)
        {
            var go = NuevaPersona("Atrapada_" + d.id, d.pos, d.color, out Transform cuerpo, d.tipo);
            go.transform.SetParent(g, true);
            if (d.tipo == TipoPersonaje.Decano) go.transform.rotation = Quaternion.Euler(0f, 150f, 0f);   // mira hacia la puerta
            var pa = go.AddComponent<PersonaAtrapada>();
            Set(pa, "nombrePersona", d.nombre);
            Set(pa, "tipo", (int)d.tipo);
            Set(pa, "ubicacion", d.ubicacion);
            Set(pa, "indicadorAyuda", Indicador(go.transform));
            int i0 = d.nombre.IndexOf(" (");
            string corto = i0 > 0 ? d.nombre.Substring(0, i0) : d.nombre;
            bool dec = d.tipo == TipoPersonaje.Decano;
            Set(pa, "cartel", Cartel(go.transform, (dec ? "DECANO MIGUEL PEINADO" : corto.ToUpper()) + " (+" + PuntajePersonaje.Puntos(d.tipo) + " pts)", dec));
            Set(pa, "puntoEncuentro", encuentro);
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

    static readonly Color FondoHUD = new Color(0.05f, 0.06f, 0.09f, 0.72f);

    // Panel con fondo negro semitransparente y borde fino claro.
    static Image Panel(string nombre, Transform padre, Vector2 ancla, Vector2 pos, Vector2 tam, Color? color = null)
    {
        var borde = Imagen(nombre, padre, new Color(1f, 1f, 1f, 0.18f), ancla, ancla, pos, tam);
        var fondo = Imagen("Fondo", borde.transform, color ?? FondoHUD, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-4f, -4f));
        return fondo;
    }

    static void MinimapaSimulacroFlecha(RectTransform padre)
    {
        void Parte(Vector2 pos, Vector2 size, float rot)
        {
            var img = Imagen("Flecha_Parte", padre, new Color(1f, 0.83f, 0.2f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot);
        }
        Parte(new Vector2(0f, -8f), new Vector2(14f, 46f), 0f);
        Parte(new Vector2(-11f, 11f), new Vector2(14f, 34f), -45f);
        Parte(new Vector2(11f, 11f), new Vector2(14f, 34f), 45f);
    }

    static void CrearHUD(GameObject jugador, Camera camara, Transform puntoEncuentro)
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
        Vector2 arribaIzq = new Vector2(0f, 1f), arribaCentro = new Vector2(0.5f, 1f), arribaDer = new Vector2(1f, 1f), abajoIzq = Vector2.zero, centro = new Vector2(0.5f, 0.5f);

        var humo = Imagen("Pantalla_Humo", c, new Color(0.35f, 0.35f, 0.35f, 0f), full0, full1, Vector2.zero, Vector2.zero);
        var roja = Imagen("Pantalla_Roja", c, new Color(0.8f, 0f, 0f, 0f), full0, full1, Vector2.zero, Vector2.zero);
        Imagen("Mira", c, Color.white, centro, centro, Vector2.zero, new Vector2(6f, 6f));
        Vector2 pad = new Vector2(-32f, -24f);

        // 1) Arriba-izquierda: misiones.
        var pMis = Panel("Panel_Misiones", c, arribaIzq, new Vector2(300f, -225f), new Vector2(560f, 410f));
        var misiones = TextoUI("Texto_Misiones", pMis.transform, full0, full1, Vector2.zero, pad, 22f, TextAlignmentOptions.TopLeft);
        misiones.lineSpacing = 8f; misiones.textWrappingMode = TextWrappingModes.Normal; misiones.overflowMode = TextOverflowModes.Truncate;

        // 2) Arriba-centro: tiempo + banner + guía con flecha.
        var pTiempo = Panel("Panel_Tiempo", c, arribaCentro, new Vector2(0f, -40f), new Vector2(720f, 58f));
        var tiempo = TextoUI("Texto_Tiempo", pTiempo.transform, full0, full1, Vector2.zero, new Vector2(-20f, 0f), 30f, TextAlignmentOptions.Center);
        tiempo.fontStyle = FontStyles.Bold;
        var banner = Imagen("Banner_Emergencia", c, new Color(0.75f, 0.02f, 0.02f, 0.88f), arribaCentro, arribaCentro, new Vector2(0f, -100f), new Vector2(720f, 50f));
        TextoUI("Texto_Banner", banner.transform, full0, full1, Vector2.zero, Vector2.zero, 28f, TextAlignmentOptions.Center).text = "<b>¡EMERGENCIA! EVACÚA A LA CANCHA</b>";
        var pGuia = Panel("Panel_SiguientePaso", c, arribaCentro, new Vector2(0f, -192f), new Vector2(860f, 120f));
        var tituloGuia = TextoUI("Titulo_Guia", pGuia.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(45f, -16f), new Vector2(-130f, 26f), 17f, TextAlignmentOptions.Left);
        tituloGuia.text = "<color=#9FC3FF><b>SIGUIENTE PASO</b></color>";
        var paso = TextoUI("Texto_Paso", pGuia.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(45f, -48f), new Vector2(-130f, 36f), 25f, TextAlignmentOptions.Left);
        paso.fontStyle = FontStyles.Bold; paso.textWrappingMode = TextWrappingModes.NoWrap; paso.overflowMode = TextOverflowModes.Ellipsis;
        paso.enableAutoSizing = true; paso.fontSizeMin = 15f; paso.fontSizeMax = 25f;
        var detalleGuia = TextoUI("Texto_DetalleGuia", pGuia.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(45f, 26f), new Vector2(-130f, 48f), 19f, TextAlignmentOptions.TopLeft);
        detalleGuia.lineSpacing = 6f;
        detalleGuia.enableAutoSizing = true; detalleGuia.fontSizeMin = 12f; detalleGuia.fontSizeMax = 19f;
        var fondoFlecha = Imagen("Fondo_Flecha", pGuia.transform, new Color(1f, 0.83f, 0.2f, 0.18f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(55f, 0f), new Vector2(90f, 90f));
        fondoFlecha.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        var flecha = UI("Flecha_Guia", fondoFlecha.transform, centro, centro, Vector2.zero, new Vector2(64f, 64f));

        // 3) Abajo-izquierda: vida + postura + controles.
        var pVida = Panel("Panel_Vida", c, abajoIzq, new Vector2(250f, 125f), new Vector2(460f, 210f));
        var textoVida = TextoUI("Etiqueta_Vida", pVida.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(100f, -22f), new Vector2(170f, 30f), 20f, TextAlignmentOptions.Left);
        textoVida.text = "<b>VIDA: 250/250</b>";
        var sliderGO = DefaultControls.CreateSlider(new DefaultControls.Resources());
        sliderGO.name = "Barra_Vida";
        var srt = sliderGO.GetComponent<RectTransform>();
        srt.SetParent(pVida.transform, false);
        srt.anchorMin = srt.anchorMax = new Vector2(0f, 1f);
        srt.anchoredPosition = new Vector2(310f, -22f);
        srt.sizeDelta = new Vector2(250f, 22f);
        var slider = sliderGO.GetComponent<Slider>();
        slider.interactable = false;
        if (slider.handleRect != null) slider.handleRect.gameObject.SetActive(false);
        if (slider.fillRect != null) slider.fillRect.GetComponent<Image>().color = new Color(0.9f, 0.15f, 0.15f);
        var estado = TextoUI("Texto_Estado", pVida.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -72f), new Vector2(-32f, 56f), 20f, TextAlignmentOptions.TopLeft);
        var controles = TextoUI("Texto_Controles", pVida.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 40f), new Vector2(-32f, 64f), 17f, TextAlignmentOptions.BottomLeft);
        controles.text = "<color=#FFD54A>WASD</color> mover  ·  <color=#FFD54A>Shift</color> correr  ·  <color=#FFD54A>Espacio</color> saltar  ·  <color=#FFD54A>E</color> interactuar\n<color=#FFD54A>C</color> agacharse  ·  <color=#FFD54A>Clic</color> usar extintor  ·  <color=#FFD54A>R</color> reiniciar al final";
        controles.lineSpacing = 8f;

        // 4) Centro-abajo: prompt [E] y avisos.
        var fondoInd = Panel("Panel_Indicacion", c, centro, new Vector2(0f, -110f), new Vector2(760f, 56f));
        var indicacion = TextoUI("Texto_Indicacion", fondoInd.transform, full0, full1, Vector2.zero, new Vector2(-20f, 0f), 28f, TextAlignmentOptions.Center);
        indicacion.color = new Color(1f, 0.92f, 0.3f); indicacion.fontStyle = FontStyles.Bold;
        var fondoAviso = Panel("Panel_Aviso", c, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(1100f, 80f));
        var aviso = TextoUI("Texto_Aviso", fondoAviso.transform, full0, full1, Vector2.zero, new Vector2(-30f, -10f), 25f, TextAlignmentOptions.Center);

        // 5) Derecha: minimapa con leyenda.
        var pMapa = Panel("Panel_Minimapa", c, arribaDer, new Vector2(-175f, -215f), new Vector2(320f, 400f), new Color(0f, 0f, 0f, 0.75f));
        var tituloMapa = TextoUI("Titulo_Mapa", pMapa.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -18f), new Vector2(-20f, 28f), 19f, TextAlignmentOptions.Center);
        tituloMapa.fontStyle = FontStyles.Bold; tituloMapa.text = "MAPA";
        var area = UI("Area_Mapa", pMapa.transform, centro, centro, new Vector2(0f, 12f), new Vector2(270f, 300f));
        var leyenda = TextoUI("Leyenda_Mapa", pMapa.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 22f), new Vector2(-16f, 40f), 14f, TextAlignmentOptions.Center);
        leyenda.text = "<color=#4DFF73>^ Tú</color>  <color=#FF9A1A>o Atrapados</color>  <color=#FFD700>* Decano</color>  <color=#59D9FF>o Misiones</color>\n<color=#FF3333>o Extintores</color>  <color=#4DFF66>o Cancha</color>  ^v otro piso";
        var mm = canvasGO.AddComponent<MinimapaSimulacro>();
        Set(mm, "areaMapa", area);
        Set(mm, "titulo", tituloMapa);
        Set(mm, "jugador", jugador.transform);
        Set(mm, "spritePunto", AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"));

        var guia = canvasGO.AddComponent<GuiaSimulacro>();
        Set(guia, "jugador", jugador.transform);
        Set(guia, "camara", camara.transform);
        Set(guia, "puntoEncuentro", puntoEncuentro);
        Set(guia, "textoPaso", paso);
        Set(guia, "textoDetalle", detalleGuia);
        Set(guia, "flecha", flecha);
        MinimapaSimulacroFlecha(flecha);

        var hud = canvasGO.AddComponent<HudSimulacro>();
        Set(hud, "textoMisiones", misiones);
        Set(hud, "textoTiempo", tiempo);
        Set(hud, "textoEstado", estado);
        Set(hud, "textoIndicacion", indicacion);
        Set(hud, "textoAviso", aviso);
        Set(hud, "bannerEmergencia", banner.gameObject);
        Set(hud, "fondoIndicacion", fondoInd.transform.parent.gameObject);
        Set(hud, "fondoAviso", fondoAviso.transform.parent.gameObject);
        Set(hud, "interaccion", jugador.GetComponent<InteraccionJugador>());
        Set(hud, "controlador", jugador.GetComponent<ControladorPrimeraPersona>());
        Set(hud, "salud", jugador.GetComponent<SaludJugador>());

        var salud = jugador.GetComponent<SaludJugador>();
        Set(salud, "barraVida", slider);
        Set(salud, "textoVida", textoVida);
        Set(salud, "pantallaRoja", roja);
        Set(salud, "pantallaHumo", humo);

        // Pantalla de resultados.
        var panel = Imagen("Panel_Resultados", c, new Color(0f, 0f, 0f, 0.85f), full0, full1, Vector2.zero, Vector2.zero);
        panel.raycastTarget = true;
        var titulo = TextoUI("Titulo_Resultado", panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 400f), new Vector2(1000f, 110f), 84f, TextAlignmentOptions.Center);
        var detalle = TextoUI("Detalle_Resultado", panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1300f, 660f), 24f, TextAlignmentOptions.Top);
        detalle.enableAutoSizing = true; detalle.fontSizeMin = 14f; detalle.fontSizeMax = 24f;
        var botonGO = TMP_DefaultControls.CreateButton(new TMP_DefaultControls.Resources());
        botonGO.name = "Boton_Reiniciar";
        var brt = botonGO.GetComponent<RectTransform>();
        brt.SetParent(panel.transform, false);
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.anchoredPosition = new Vector2(0f, -400f);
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
