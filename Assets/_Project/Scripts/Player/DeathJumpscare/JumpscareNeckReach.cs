using System;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace FactoryEscape.Player
{
    // 점프스케어 복제본의 목을 뱀처럼 늘여 머리를 끝점까지 뻗는다. 몸·다리는 그 자리에 둔다.
    // 원래 목 뼈는 마디가 짧고(4마디 0.24m) 정점이 한 뼈에 몰려 있어 늘이면 마디 사이가 찢어진다.
    // 그래서 Editor에서 목 정점의 가중치를 목 축을 따라 촘촘한 새 뼈(Segments+1개)에 고르게 나눈 값을 구워 두고,
    // 여기서는 복제본 메시 사본에만 입힌다. 원본 FBX·실제 괴물 메시는 그대로다.
    // 늘이기 전(weight 0)에는 새 뼈가 원래 목 뼈를 그대로 따라가 공격 자세의 목 모양과 같다.
    public sealed class JumpscareNeckReach
    {
        private const int Version = 1;

        private readonly SkinnedMeshRenderer _renderer;
        private readonly Mesh _mesh;
        private readonly Transform _head;
        private readonly Transform[] _chain;
        private readonly Matrix4x4[] _chainBind;
        private readonly float[] _chainAt;
        private readonly Transform[] _segments;
        private readonly Vector3 _baseBind;
        private readonly Vector3 _headBind;
        private readonly Quaternion _neckBind;
        private readonly Vector3 _axis;
        private readonly Vector3[] _restPosition;
        private readonly Quaternion[] _restRotation;
        private readonly Vector3[] _reachPosition;

        private JumpscareNeckReach(
            SkinnedMeshRenderer renderer,
            Mesh mesh,
            Transform head,
            Transform[] chain,
            Matrix4x4[] chainBind,
            Transform[] segments,
            Vector3 baseBind,
            Vector3 headBind,
            Quaternion neckBind
        )
        {
            _renderer = renderer;
            _mesh = mesh;
            _head = head;
            _chain = chain;
            _chainBind = chainBind;
            _segments = segments;
            _baseBind = baseBind;
            _headBind = headBind;
            _neckBind = neckBind;
            _axis = Quaternion.Inverse(neckBind) * (headBind - baseBind).normalized;
            _chainAt = new float[chain.Length];
            var span = headBind - baseBind;
            for (int i = 0; i < chain.Length; i++)
            {
                var at = chainBind[i].GetColumn(3);
                _chainAt[i] = Mathf.Clamp01(
                    Vector3.Dot((Vector3)at - baseBind, span) / span.sqrMagnitude
                );
            }

            _chainAt[0] = 0f;
            _chainAt[chain.Length - 1] = 1f;
            _restPosition = new Vector3[segments.Length];
            _restRotation = new Quaternion[segments.Length];
            _reachPosition = new Vector3[segments.Length];
        }

        // model에서 neckBones(아래부터)와 head를 쓰는 렌더러를 찾아 구운 가중치를 입힌다. 데이터가 맞지 않으면 null이다.
        public static JumpscareNeckReach Create(
            Transform model,
            Transform head,
            TextAsset data,
            string neckBones
        )
        {
            var names = neckBones.Split(',');
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bones = renderer.bones;
                int headIndex = Array.IndexOf(bones, head);
                if (headIndex < 0 || renderer.sharedMesh == null)
                {
                    continue;
                }

                var chain = new Transform[names.Length + 1];
                var indices = new int[names.Length + 1];
                bool found = true;
                for (int i = 0; i < names.Length; i++)
                {
                    indices[i] = Array.FindIndex(
                        bones,
                        bone => bone != null && bone.name == names[i].Trim()
                    );
                    found &= indices[i] >= 0;
                    chain[i] = found ? bones[indices[i]] : null;
                }

                if (!found)
                {
                    continue;
                }

                chain[names.Length] = head;
                indices[names.Length] = headIndex;
                return Build(renderer, model, head, chain, indices, data);
            }

            Debug.LogWarning(
                "[JumpscareNeckReach] 목 뼈를 쓰는 렌더러가 없어 목을 늘이지 않습니다."
            );
            return null;
        }

        private static JumpscareNeckReach Build(
            SkinnedMeshRenderer renderer,
            Transform model,
            Transform head,
            Transform[] chain,
            int[] indices,
            TextAsset data
        )
        {
            using var reader = new BinaryReader(new MemoryStream(data.bytes));
            int version = reader.ReadInt32();
            int vertexCount = reader.ReadInt32();
            int originalBones = reader.ReadInt32();
            int segmentCount = reader.ReadInt32() + 1;
            var source = renderer.sharedMesh;
            if (
                version != Version
                || vertexCount != source.vertexCount
                || originalBones != renderer.bones.Length
            )
            {
                Debug.LogWarning(
                    "[JumpscareNeckReach] 구운 목 가중치가 메시와 맞지 않아 목을 늘이지 않습니다."
                );
                return null;
            }

            var baseBind = ReadVector(reader);
            var headBind = ReadVector(reader);
            var neckBind = new Quaternion(
                reader.ReadSingle(),
                reader.ReadSingle(),
                reader.ReadSingle(),
                reader.ReadSingle()
            );
            var bindposes = new Matrix4x4[reader.ReadInt32()];
            for (int i = 0; i < bindposes.Length; i++)
            {
                var matrix = new Matrix4x4();
                for (int m = 0; m < 16; m++)
                {
                    matrix[m] = reader.ReadSingle();
                }

                bindposes[i] = matrix;
            }

            var perVertex = new NativeArray<byte>(vertexCount, Allocator.Temp);
            var weights = new System.Collections.Generic.List<BoneWeight1>(vertexCount * 3);
            for (int v = 0; v < vertexCount; v++)
            {
                byte count = reader.ReadByte();
                perVertex[v] = count;
                for (int k = 0; k < count; k++)
                {
                    weights.Add(
                        new BoneWeight1
                        {
                            boneIndex = reader.ReadUInt16(),
                            weight = reader.ReadSingle(),
                        }
                    );
                }
            }

            var weightArray = new NativeArray<BoneWeight1>(weights.ToArray(), Allocator.Temp);
            var mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = source.name + "_JumpscareNeck";
            mesh.bindposes = bindposes;
            mesh.SetBoneWeights(perVertex, weightArray);
            perVertex.Dispose();
            weightArray.Dispose();

            var segments = new Transform[segmentCount];
            var allBones = new Transform[originalBones + segmentCount];
            Array.Copy(renderer.bones, allBones, originalBones);
            for (int i = 0; i < segmentCount; i++)
            {
                segments[i] = new GameObject($"JumpscareNeck_{i:00}").transform;
                segments[i].SetParent(model, false);
                allBones[originalBones + i] = segments[i];
            }

            var chainBind = new Matrix4x4[chain.Length];
            for (int i = 0; i < chain.Length; i++)
            {
                chainBind[i] = bindposes[indices[i]].inverse;
            }

            renderer.bones = allBones;
            renderer.sharedMesh = mesh;
            return new JumpscareNeckReach(
                renderer,
                mesh,
                head,
                chain,
                chainBind,
                segments,
                baseBind,
                headBind,
                neckBind
            );
        }

        private static Vector3 ReadVector(BinaryReader reader)
        {
            return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }

        // 늘이기 전 목 자세를 기록한다. 애니메이션·공격 자세가 정해진 뒤, 머리를 옮기거나 돌리기 전에 부른다.
        public void CaptureRest()
        {
            var rendererMatrix = _renderer.transform.localToWorldMatrix;
            var rendererRotation = _renderer.transform.rotation;
            int last = _segments.Length - 1;
            for (int j = 0; j <= last; j++)
            {
                float u = j / (float)last;
                var bindPoint = rendererMatrix.MultiplyPoint3x4(
                    Vector3.Lerp(_baseBind, _headBind, u)
                );
                int i = 0;
                while (i < _chain.Length - 2 && u > _chainAt[i + 1])
                {
                    i++;
                }

                float f = Mathf.InverseLerp(_chainAt[i], _chainAt[i + 1], u);
                _restPosition[j] = Vector3.Lerp(
                    Follow(i, rendererMatrix).MultiplyPoint3x4(bindPoint),
                    Follow(i + 1, rendererMatrix).MultiplyPoint3x4(bindPoint),
                    f
                );
                _restRotation[j] =
                    Quaternion.Slerp(Turn(i, rendererRotation), Turn(i + 1, rendererRotation), f)
                    * rendererRotation
                    * _neckBind;
            }
        }

        // 머리 뼈를 최종 자리·방향(카메라를 노려봄)에 둔 뒤 부른다. 목 뿌리에서 원래 목 방향으로 솟았다가
        // 머리 아래로 들어가는 S자 곡선을 만들고, 뿌리에서 머리로 흘러가는 굽이침을 더한다.
        // weight는 늘인 정도(0 원래 목, 1 곡선), settle은 다 뻗은 뒤 굽이침이 잦아드는 정도다.
        public void Pose(float weight, float settle, float time, Vector3 viewRight)
        {
            int last = _segments.Length - 1;
            var rendererRotation = _renderer.transform.rotation;
            var headTurn =
                _head.rotation
                * Quaternion.Inverse(rendererRotation * _chainBind[_chain.Length - 1].rotation);
            var headFrame = headTurn * rendererRotation * _neckBind;
            var root = _restPosition[0];
            var tip = _head.position;
            var span = tip - root;
            float length = span.magnitude;
            var rise = (_restPosition[last] - root).normalized;
            var enter = headFrame * _axis;
            var c1 = root + (rise * (length * 0.4f));
            var c2 = tip - (enter * (length * 0.4f));
            var side = Vector3.Cross(rise, span);
            side = side.sqrMagnitude > 1e-6f ? side.normalized : viewRight;
            var lift = Vector3.Cross(span.normalized, side);
            float amplitude = Mathf.Min(0.2f, length * 0.14f) * (1f - (0.7f * settle));
            var shift = tip - _restPosition[last];
            for (int j = 0; j <= last; j++)
            {
                float u = j / (float)last;
                float a = 1f - u;
                var point =
                    (a * a * a * root)
                    + (3f * a * a * u * c1)
                    + (3f * a * u * u * c2)
                    + (u * u * u * tip);
                float envelope = Mathf.Sin(u * Mathf.PI);
                float phase = ((u * 1.3f) - (time * 1.6f)) * Mathf.PI * 2f;
                point += side * (amplitude * envelope * Mathf.Sin(phase));
                point += lift * (amplitude * 0.5f * envelope * Mathf.Cos(phase));
                _reachPosition[j] = point;
            }

            for (int j = 0; j <= last; j++)
            {
                float u = j / (float)last;
                var tangent =
                    j < last
                        ? _reachPosition[j + 1] - _reachPosition[j]
                        : _reachPosition[j] - _reachPosition[j - 1];
                var reachRotation =
                    Quaternion.FromToRotation(_restRotation[j] * _axis, tangent) * _restRotation[j];
                var rotation = Quaternion.Slerp(_restRotation[j], reachRotation, weight);
                // 머리에 가까울수록 머리 방향을 따라 목과 머리 사이가 비틀리지 않게 한다.
                rotation = Quaternion.Slerp(
                    rotation,
                    headFrame,
                    Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, u))
                );
                // 늘이기 전에도 목 끝은 옮겨진 머리에 붙어 있어야 하므로 원래 목을 머리 쪽으로 비례해 민다.
                var position = Vector3.Lerp(
                    _restPosition[j] + (shift * u),
                    _reachPosition[j],
                    weight
                );
                _segments[j].SetPositionAndRotation(position, rotation);
            }
        }

        // 원래 목 뼈 i가 기본 자세에서 지금 자세로 옮긴 변환. 그 뼈에 붙은 점이 어디로 갔는지 계산한다.
        private Matrix4x4 Follow(int i, Matrix4x4 rendererMatrix)
        {
            return _chain[i].localToWorldMatrix * (rendererMatrix * _chainBind[i]).inverse;
        }

        private Quaternion Turn(int i, Quaternion rendererRotation)
        {
            return _chain[i].rotation
                * Quaternion.Inverse(rendererRotation * _chainBind[i].rotation);
        }

        public void Dispose()
        {
            if (_mesh != null)
            {
                UnityEngine.Object.Destroy(_mesh);
            }
        }
    }
}
