#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Verificación automática del escenario (modo batch):
//   Unity -batchmode -quit -projectPath . -executeMethod VerificarEscenarioFICCT.Verificar
// Comprueba rutas completas de los 27 NPC hasta el punto de encuentro, que ningún tramo de ruta
// atraviese muros (Linecast a 1.1 m) ni salte entre pisos fuera de la escalera, spawns limpios,
// NavMesh sin islas elevadas y referencias de los componentes nuevos sin nulos.
public static class VerificarEscenarioFICCT
{
    static bool EnEscalera(Vector3 p) => p.x < 10.3f && p.z > 11f && p.z < 25f && p.x > -0.3f;

    public static void Verificar()
    {
        var escena = EditorSceneManager.OpenScene("Assets/Scenes/Escenario.unity");
        int errores = 0;
        var encuentro = GameObject.Find("PuntoEncuentro");
        var agentes = Object.FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Include);
        int ok = 0, fallan = 0, cruces = 0, saltos = 0, spawnsMal = 0;
        var ruta = new NavMeshPath();
        foreach (var ag in agentes)
        {
            Vector3 p = ag.transform.position;
            string n = ag.name;
            if (!NavMesh.SamplePosition(p, out NavMeshHit h, 0.6f, NavMesh.AllAreas) || Mathf.Abs(h.position.y - p.y) > 0.2f)
            { spawnsMal++; Debug.Log("[VERIF] SPAWN fuera del NavMesh: " + n + " " + p); continue; }
            var cols = Physics.OverlapCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore)
                .Where(c => c.GetComponentInParent<NavMeshAgent>() == null && c.GetComponentInParent<CharacterController>() == null).ToArray();
            if (cols.Length > 0) { spawnsMal++; Debug.Log("[VERIF] SPAWN dentro de " + cols[0].name + ": " + n + " " + p); }
            NavMesh.SamplePosition(encuentro.transform.position, out NavMeshHit he, 2f, NavMesh.AllAreas);
            NavMesh.CalculatePath(h.position, he.position, NavMesh.AllAreas, ruta);
            if (ruta.status != NavMeshPathStatus.PathComplete) { fallan++; Debug.Log("[VERIF] RUTA " + ruta.status + ": " + n); continue; }
            ok++;
            var c0 = ruta.corners;
            for (int i = 1; i < c0.Length; i++)
            {
                Vector3 a = c0[i - 1], b = c0[i];
                float dy = Mathf.Abs(b.y - a.y);
                if (dy > 1.2f && !(EnEscalera(a) && EnEscalera(b))) { saltos++; Debug.Log("[VERIF] SALTO vertical " + dy.ToString("0.00") + " en " + n + " " + a + "->" + b); }
                // Desplaza el punto de prueba 1.1 m sobre el NavMesh a lo largo del tramo.
                int pasos = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.5f));
                for (int k = 0; k < pasos; k++)
                {
                    Vector3 q0 = Vector3.Lerp(a, b, k / (float)pasos) + Vector3.up * 1.1f;
                    Vector3 q1 = Vector3.Lerp(a, b, (k + 1) / (float)pasos) + Vector3.up * 1.1f;
                    var hits = Physics.RaycastAll(q0, q1 - q0, Vector3.Distance(q0, q1), ~0, QueryTriggerInteraction.Ignore);
                    var muro = hits.FirstOrDefault(x => x.collider.GetComponentInParent<NavMeshAgent>() == null
                        && x.collider.GetComponentInParent<CharacterController>() == null
                        && !x.collider.name.Contains("Hoja") && !x.collider.name.Contains("Escombro") && !x.collider.name.Contains("Bloqueo"));
                    if (muro.collider != null) { cruces++; Debug.Log("[VERIF] CRUCE de " + muro.collider.name + " (" + muro.collider.transform.parent?.name + ") por " + n + " en " + muro.point); break; }
                }
            }
        }
        Debug.Log("[VERIF] agentes total=" + agentes.Length + " ok=" + ok + " fallan=" + fallan + " cruces_muro=" + cruces + " saltos_piso=" + saltos + " spawns_mal=" + spawnsMal);
        errores += fallan + cruces + saltos + spawnsMal;

        // Islas de NavMesh elevadas (encima de muebles/muros) dentro del edificio.
        var tri = NavMesh.CalculateTriangulation();
        int elevados = 0; var ejemplos = new List<string>();
        foreach (var v in tri.vertices)
        {
            if (v.x < 0.2f || v.x > 23.8f || v.z < 0.2f || v.z > 65.8f || EnEscalera(v)) continue;
            float rel = (v.y - 0.35f) / 3.3f;
            float d = Mathf.Abs(rel - Mathf.Round(rel)) * 3.3f;
            if (d > 0.25f) { elevados++; if (ejemplos.Count < 8) ejemplos.Add(v.ToString()); }
        }
        Debug.Log("[VERIF] navmesh vertices=" + tri.vertices.Length + " elevados_en_edificio=" + elevados + " " + string.Join(" ", ejemplos));

        // Referencias nulas en los componentes nuevos.
        int nulos = 0, comps = 0;
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (!(mb is MinimapaSimulacro || mb is GuiaSimulacro || mb is AnimacionPersona || mb is HudSimulacro)) continue;
            comps++;
            var so = new SerializedObject(mb); var it = so.GetIterator();
            while (it.NextVisible(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == null && it.name != "m_Script")
                { nulos++; Debug.Log("[VERIF] NULO " + mb.GetType().Name + "." + it.name + " en " + mb.name); }
        }
        Debug.Log("[VERIF] componentes Minimapa=" + Object.FindObjectsByType<MinimapaSimulacro>().Length + " Guia=" + Object.FindObjectsByType<GuiaSimulacro>().Length
            + " AnimacionPersona=" + Object.FindObjectsByType<AnimacionPersona>().Length + " revisados=" + comps + " nulos=" + nulos);
        errores += nulos;
        Debug.Log("[VERIF] RESULTADO " + (errores == 0 ? "OK" : "FALLA errores=" + errores));
    }
}
#endif
