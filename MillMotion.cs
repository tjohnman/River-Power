using NSMedieval.BuildingComponents;
using UnityEngine;

namespace GrainToLoaf
{
    // One instance per finished model. Keep the game's renderer, material,
    // layer visibility and selection effects. Never edit the shared asset.
    public sealed class MillMotion : MonoBehaviour
    {
        MeshFilter filter;
        Mesh original, moving;
        Vector3[] rest, normals, vertices, rotated;
        Vector2[] uv;
        Vector3 pivot, axis;
        float angle, retryAt;
        static readonly Vector3 Runner = new Vector3(0.255f, 1.20f, 0);

        public static void Turn(BaseBuildingInstance drive, BaseBuildingInstance stones, float degrees)
        {
            var shaft = Find(drive, false);
            var bench = Find(stones, true);
            if (!shaft && !bench) return;
            float next = ((shaft ? shaft.angle : bench.angle) + degrees) % 360;
            if (shaft) shaft.Rotate(next);
            if (bench) bench.Rotate(next);
        }

        static MillMotion Find(BaseBuildingInstance building, bool bench)
        {
            var root = building.GetTransform();
            if (!root) return null;
            var motion = root.GetComponent<MillMotion>();
            if (!motion) motion = root.gameObject.AddComponent<MillMotion>();
            if (!motion.filter || motion.filter.sharedMesh != motion.moving)
            {
                if (Time.unscaledTime < motion.retryAt) return null;
                motion.Release();
                // Older General packages have static, non-readable meshes.
                motion.retryAt = Time.unscaledTime + 1;
                foreach (var candidate in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = candidate.sharedMesh;
                    if (candidate.name != "finished" || !mesh || !mesh.isReadable ||
                        mesh.name != building.BlueprintId) continue;
                    motion.Bind(candidate, bench);
                    motion.retryAt = 0;
                    break;
                }
            }
            return motion.moving ? motion : null;
        }

        void Bind(MeshFilter target, bool bench)
        {
            filter = target;
            original = target.sharedMesh;
            moving = Instantiate(original);
            moving.name = original.name;
            moving.MarkDynamic();
            rest = original.vertices;
            normals = original.normals;
            uv = original.uv;
            vertices = moving.vertices;
            rotated = moving.normals;
            pivot = bench ? new Vector3(1, 0.77f, 0.13f) : new Vector3(0, 0.77f, 0);
            axis = bench ? Vector3.forward : Vector3.right;
            target.sharedMesh = moving;
        }

        void Rotate(float degrees)
        {
            angle = degrees;
            // V=0.25 marks the axle and spur, V=0.75 the faster spindle
            // and upper stone. Rebuild from rest to avoid cumulative drift.
            var shaft = Quaternion.AngleAxis(degrees, axis);
            var spindle = Quaternion.AngleAxis(-3 * degrees, Vector3.up);
            for (int i = 0; i < uv.Length; i++)
            {
                float tag = uv[i].y;
                if (tag == 0.5f) continue;
                var origin = tag < 0.5f ? pivot : Runner;
                var rotation = tag < 0.5f ? shaft : spindle;
                vertices[i] = origin + rotation * (rest[i] - origin);
                rotated[i] = rotation * normals[i];
            }
            moving.vertices = vertices;
            moving.normals = rotated;
            moving.RecalculateBounds();
        }

        void Release()
        {
            if (filter && filter.sharedMesh == moving) filter.sharedMesh = original;
            if (moving) Destroy(moving);
            moving = null;
            filter = null;
        }

        void OnDestroy() => Release();
    }
}
