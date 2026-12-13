using UnityEngine;

namespace B3AMod
{
    internal sealed class B3AEraFlashPool : MonoBehaviour
    {
        static B3AEraFlashPool current;
        ParticleSystem[] systems;
        Material material;
        int next;
        internal static void Prepare()
        {
            if (current != null)
                return;
            current = new GameObject("B3A prewarmed ERA cosmetic pool").AddComponent<B3AEraFlashPool>();
            current.Build();
        }

        void Build()
        {
            material = new Material(Shader.Find("Sprites/Default"));
            systems = new ParticleSystem[4];
            for (int i = 0; i < systems.Length; i++)
            {
                var go = new GameObject("Pooled ERA flash " + i);
                go.transform.SetParent(transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = false;
                main.playOnAwake = false;
                main.duration = .3f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.12f, .35f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3, 9);
                main.startSize = new ParticleSystem.MinMaxCurve(.025f, .09f);
                main.startColor = new Color(1, .55f, .12f, .9f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 64;
                var emission = ps.emission;
                emission.enabled = false;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = .08f;
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
                // Allocate the particle buffers during installation, then clear the flash.
                ps.Emit(32);
                ps.Simulate(.4f, true, false);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                systems[i] = ps;
            }
        }

        internal static void Emit(Vector3 point)
        {
            Prepare();
            var ps = current.systems[current.next++ % current.systems.Length];
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.position = point;
            ps.Play();
            ps.Emit(32);
        }

        void OnDestroy()
        {
            if (material != null)
                Destroy(material);
            if (current == this)
                current = null;
        }
    }
}
