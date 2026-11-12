using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryEscape.Player
{
    // 점프스케어 복제본의 메시에 Editor에서 미리 구운 부드러운 노멀을 입힌다. 정점 위치·UV·가중치는 원본 그대로다.
    // 원본 FBX 노멀은 같은 위치에서 크게 갈라져 조명을 받으면 각진 면이 드러난다. 노멀만 바꾼 복사본을 원본 메시당 한 번 만든다.
    public sealed class JumpscareSmoothNormals : MonoBehaviour
    {
        private static readonly Dictionary<Mesh, Mesh> _cache = new();

        [SerializeField]
        private SkinnedMeshRenderer _renderer;

        // 정점마다 x·y·z를 short(-32767~32767)로 저장한 노멀.
        [SerializeField]
        private TextAsset _normals;

        private void Awake()
        {
            var source = _renderer.sharedMesh;
            if (!_cache.TryGetValue(source, out var smooth) || smooth == null)
            {
                smooth = Build(source);
                _cache[source] = smooth;
            }

            _renderer.sharedMesh = smooth;
        }

        private Mesh Build(Mesh source)
        {
            var bytes = _normals.bytes;
            var normals = new Vector3[source.vertexCount];
            if (bytes.Length != normals.Length * 6)
            {
                Debug.LogWarning(
                    $"[JumpscareSmoothNormals] 정점 수가 달라 원본 노멀을 씁니다: {name}"
                );
                return source;
            }

            for (int i = 0; i < normals.Length; i++)
            {
                int o = i * 6;
                normals[i] = new Vector3(
                    System.BitConverter.ToInt16(bytes, o) / 32767f,
                    System.BitConverter.ToInt16(bytes, o + 2) / 32767f,
                    System.BitConverter.ToInt16(bytes, o + 4) / 32767f
                ).normalized;
            }

            var copy = Instantiate(source);
            copy.name = source.name + "_SmoothNormals";
            if (copy.isReadable)
            {
                copy.SetNormals(normals);
            }
            else
            {
                // 원본 FBX는 Read/Write가 꺼져 있어 SetNormals가 막힌다(Play에서 오류). 원본 설정을 바꾸지 않고
                // 복사본의 GPU 정점 버퍼에서 노멀 자리만 바꿔 쓴다. 원본 메시당 한 번이다.
                WriteNormalsOnGpu(copy, normals);
            }

            return copy;
        }

        private static void WriteNormalsOnGpu(Mesh mesh, Vector3[] normals)
        {
            const VertexAttribute Normal = VertexAttribute.Normal;
            if (
                !mesh.HasVertexAttribute(Normal)
                || mesh.GetVertexAttributeFormat(Normal) != VertexAttributeFormat.Float32
                || mesh.GetVertexAttributeDimension(Normal) != 3
            )
            {
                Debug.LogWarning(
                    $"[JumpscareSmoothNormals] 노멀 형식이 달라 원본 노멀을 씁니다: {mesh.name}"
                );
                return;
            }

            int stream = mesh.GetVertexAttributeStream(Normal);
            int offset = mesh.GetVertexAttributeOffset(Normal);
            int stride = mesh.GetVertexBufferStride(stream);
            mesh.vertexBufferTarget |= GraphicsBuffer.Target.Raw;
            using var buffer = mesh.GetVertexBuffer(stream);
            var data = new byte[stride * mesh.vertexCount];
            buffer.GetData(data);
            for (int i = 0; i < normals.Length; i++)
            {
                int at = (i * stride) + offset;
                WriteFloat(data, at, normals[i].x);
                WriteFloat(data, at + 4, normals[i].y);
                WriteFloat(data, at + 8, normals[i].z);
            }

            buffer.SetData(data);
        }

        private static void WriteFloat(byte[] data, int at, float value)
        {
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(value), 0, data, at, 4);
        }
    }
}
