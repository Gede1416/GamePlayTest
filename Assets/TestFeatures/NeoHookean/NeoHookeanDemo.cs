using Unity.Core;
using Unity.Entities;
using UnityEngine;

namespace NeoHookean
{
    public sealed class NeoHookeanDemo : MonoBehaviour
    {
        [SerializeField] Shader gridShader;
        [SerializeField] Camera view;
        World world;
        NeoHookeanSystem solver;
        Entity body;
        Mesh surface;
        Material material;
        int[] surfaceNodes;
        Vector3[] vertices;
        float cycleTime;
        bool paused;

        void OnEnable()
        {
            world = new World("Neo-Hookean");
            solver = world.GetOrCreateSystemManaged<NeoHookeanSystem>();
            body = Specimen.Create(world.EntityManager);
            surface = new Mesh { name = "Neo-Hookean Surface" };
            surface.MarkDynamic();
            surfaceNodes = Specimen.BuildSurface(surface);
            vertices = new Vector3[surfaceNodes.Length];
            material = new Material(gridShader);
            paused = false;
        }

        void FixedUpdate()
        {
            if (paused) return;
            world.SetTime(new TimeData(Time.fixedTimeAsDouble, Time.fixedDeltaTime));
            solver.Update();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space)) paused = !paused;
        }

        void LateUpdate()
        {
            var manager = world.EntityManager;
            var nodes = manager.GetBuffer<Node>(body, true);
            cycleTime = manager.GetComponentData<LoadCycle>(body).Time;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = nodes[surfaceNodes[i]].Position;
            surface.vertices = vertices;
            surface.RecalculateNormals();
            surface.RecalculateBounds();
            view.orthographicSize = Mathf.Max(2.35f, 3.7f / view.aspect);
            Graphics.DrawMesh(surface, transform.localToWorldMatrix, material, gameObject.layer);
        }

        void OnGUI()
        {
            string phase = cycleTime < LoadCycle.Ramp ? "Stretch + twist" :
                cycleTime < LoadCycle.Release ? "Hold" : "Free recovery";
            GUI.Label(new Rect(22, 16, 360, 28), "<b>Neo-Hookean</b>    /    DOTS    +    Tetrahedral FEM");
            GUI.Label(new Rect(22, 40, 280, 28), phase);
            GUI.Label(new Rect(22, Screen.height - 42, 200, 28), paused ? "[Space]  Resume" : "[Space]  Pause");
        }

        void OnDisable()
        {
            world.Dispose();
            Destroy(surface);
            Destroy(material);
        }
    }
}
