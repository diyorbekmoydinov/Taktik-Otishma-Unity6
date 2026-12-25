using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Har bir FPS viewmodel prefabi (ACR_FPS_Hands, Saiga_FPS_Hands, M16A3_FPS_Hands) uchun
/// kalibrlangan bog'lanishlar va animatsiya imkoniyatlari pasporti (Zero-GC).
/// </summary>
public class FpsViewmodelRig : MonoBehaviour
{
    public Animator animator;
    public Transform muzzlePoint;
    public Transform ejectionPort;

    public Vector3 hipLocalPos = Vector3.zero;
    public Vector3 adsLocalPos = new Vector3(-0.08f, 0.03f, -0.05f);
    public Vector3 adsLocalEuler = Vector3.zero;
    public Vector3 sprintLocalPos = new Vector3(0.03f, -0.04f, 0.02f);
    public Vector3 sprintLocalEuler = new Vector3(10f, -20f, 5f);

    public float reloadDuration = 2.0f;
    public float reloadEmptyDuration = 2.4f;

    public bool hasEmptyReload;
    public bool hasWalkAnim;
    public bool hasRunAnim;
    public bool hasInspectAnim;
    public bool hasDrawAnim;

    private struct WeldPosKey : IEquatable<WeldPosKey>
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Z;

        public WeldPosKey(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public bool Equals(WeldPosKey other) => X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object obj) => obj is WeldPosKey other && Equals(other);
        public override int GetHashCode()
        {
            unchecked
            {
                int h = X * 73856093;
                h = (h * 397) ^ (Y * 19349663);
                h = (h * 397) ^ (Z * 83492791);
                return h;
            }
        }
    }

    private struct BoundaryEdgeInfo
    {
        public int OrigA;
        public int OrigB;
        public int OrigThird;
        public int WeldA;
        public int WeldB;
        public int Submesh;
        public int Count;
    }

    private static readonly Dictionary<Mesh, Mesh> SealedSleeveMeshCache = new Dictionary<Mesh, Mesh>(16);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SealedSleeveMeshCache.Clear();
    }

    /// <summary>
    /// Birinchi shaxs qo'l modellarining ochiq yelka yeng chetlarini (chap/o'ng qo'l uchi)
    /// ortiqcha uzun nay qilib chiqarmasdan, o'z joyida ichkariga bukilgan zich qopqoq bilan yopadi;
    /// natijada na uzun yeng devori, na ochiq bo'shliq ko'rinadi.
    /// </summary>
    public static bool TryExtendAndCapArmSleeves(Mesh src, Transform[] bones, out Mesh extended)
    {
        extended = null;
        if (src == null || !src.isReadable || bones == null) return false;
        if (src.name != null && src.name.IndexOf("_SleevesSealed", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (SealedSleeveMeshCache.TryGetValue(src, out Mesh cached) && cached != null)
        {
            extended = cached;
            return true;
        }

        Matrix4x4[] bindPoses = src.bindposes;
        BoneWeight[] srcWeights = src.boneWeights;
        Vector3[] srcVerts = src.vertices;
        if (bindPoses == null || srcWeights == null || srcVerts == null) return false;
        if (bones.Length != bindPoses.Length || srcWeights.Length != srcVerts.Length) return false;

        int upL = -1, armRootL = -1, foreL = -1;
        int upR = -1, armRootR = -1, foreR = -1;
        bool[] proxLeftMask = new bool[bones.Length];
        bool[] proxRightMask = new bool[bones.Length];
        bool anyProxBone = false;

        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            string n = bones[i].name;
            bool isForeOrLower = n.IndexOf("fore", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 n.IndexOf("lower", StringComparison.OrdinalIgnoreCase) >= 0;

            if (n.IndexOf("UpArm_L", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("upperarm_L.L", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("UpperArm_L", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("shoulder_L.L", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                upL = i;
                proxLeftMask[i] = true;
                anyProxBone = true;
            }
            else if (!isForeOrLower &&
                     (string.Equals(n, "Arm_L", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(n, "L_arm", StringComparison.OrdinalIgnoreCase)))
            {
                armRootL = i;
                proxLeftMask[i] = true;
                anyProxBone = true;
            }
            else if (n.IndexOf("Forearm_L", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("lowerarm_L.L", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("LowerArm_L", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                foreL = i;
            }
            else if (n.IndexOf("UpArm_R", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("upperarm_L.R", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("UpperArm_R", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("shoulder_L.R", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                upR = i;
                proxRightMask[i] = true;
                anyProxBone = true;
            }
            else if (!isForeOrLower &&
                     (string.Equals(n, "Arm_R", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(n, "R_arm", StringComparison.OrdinalIgnoreCase)))
            {
                armRootR = i;
                proxRightMask[i] = true;
                anyProxBone = true;
            }
            else if (n.IndexOf("Forearm_R", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("lowerarm_L.R", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("LowerArm_R", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                foreR = i;
            }
        }

        if (!anyProxBone) return false;
        if (upL < 0) upL = armRootL;
        if (upR < 0) upR = armRootR;

        bool hasDirL = upL >= 0 && foreL >= 0;
        bool hasDirR = upR >= 0 && foreR >= 0;
        Vector3 shoulderDirL = hasDirL
            ? ((Vector3)bindPoses[upL].inverse.GetColumn(3) - (Vector3)bindPoses[foreL].inverse.GetColumn(3)).normalized
            : Vector3.zero;
        Vector3 shoulderDirR = hasDirR
            ? ((Vector3)bindPoses[upR].inverse.GetColumn(3) - (Vector3)bindPoses[foreR].inverse.GetColumn(3)).normalized
            : Vector3.zero;

        // 1. UV tikuv choklari (seam) tufayli ajralgan nuqtalarni fazoviy pozitsiya bo'yicha birlashtiramiz:
        float boundsDiag = Mathf.Max(0.01f, src.bounds.size.magnitude);
        float cell = Mathf.Max(1e-5f, boundsDiag * 0.0004f);
        int origCount = srcVerts.Length;
        int[] weldIds = new int[origCount];
        Dictionary<WeldPosKey, int> weldMap = new Dictionary<WeldPosKey, int>(origCount);
        int nextWeldId = 0;
        for (int v = 0; v < origCount; v++)
        {
            Vector3 p = srcVerts[v];
            WeldPosKey key = new WeldPosKey(
                Mathf.RoundToInt(p.x / cell),
                Mathf.RoundToInt(p.y / cell),
                Mathf.RoundToInt(p.z / cell));
            if (!weldMap.TryGetValue(key, out int wid))
            {
                wid = nextWeldId++;
                weldMap[key] = wid;
            }
            weldIds[v] = wid;
        }

        int subCount = src.subMeshCount;
        List<int>[] subTris = new List<int>[subCount];
        Dictionary<ulong, int> edgeLookup = new Dictionary<ulong, int>(origCount * 2);
        List<BoundaryEdgeInfo> allEdges = new List<BoundaryEdgeInfo>(origCount * 2);

        for (int sub = 0; sub < subCount; sub++)
        {
            int[] tris = src.GetTriangles(sub);
            subTris[sub] = new List<int>(tris);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int i0 = tris[i];
                int i1 = tris[i + 1];
                int i2 = tris[i + 2];
                int w0 = weldIds[i0];
                int w1 = weldIds[i1];
                int w2 = weldIds[i2];
                if (w0 == w1 || w1 == w2 || w2 == w0) continue;

                AccumulateEdge(i0, i1, i2, w0, w1, sub, edgeLookup, allEdges);
                AccumulateEdge(i1, i2, i0, w1, w2, sub, edgeLookup, allEdges);
                AccumulateEdge(i2, i0, i1, w2, w0, sub, edgeLookup, allEdges);
            }
        }

        // 2. Faqat 1 ta uchburchak bilan chegaradosh haqiqiy ochiq qirralarni (cuff loops) ajratamiz:
        List<BoundaryEdgeInfo> openEdges = new List<BoundaryEdgeInfo>(128);
        Dictionary<int, List<int>> adjFromWeld = new Dictionary<int, List<int>>(128);
        for (int i = 0; i < allEdges.Count; i++)
        {
            if (allEdges[i].Count != 1) continue;
            int idx = openEdges.Count;
            BoundaryEdgeInfo be = allEdges[i];
            openEdges.Add(be);
            if (!adjFromWeld.TryGetValue(be.WeldA, out List<int> list))
            {
                list = new List<int>(2);
                adjFromWeld[be.WeldA] = list;
            }
            list.Add(idx);
        }
        if (openEdges.Count < 8) return false;

        bool[] edgeUsed = new bool[openEdges.Count];
        List<List<BoundaryEdgeInfo>> sleeveLoops = new List<List<BoundaryEdgeInfo>>(2);

        for (int i = 0; i < openEdges.Count; i++)
        {
            if (edgeUsed[i]) continue;
            List<BoundaryEdgeInfo> loop = new List<BoundaryEdgeInfo>(32);
            int curIdx = i;
            int startWeld = openEdges[curIdx].WeldA;
            bool closed = false;

            while (curIdx >= 0 && !edgeUsed[curIdx])
            {
                edgeUsed[curIdx] = true;
                BoundaryEdgeInfo cur = openEdges[curIdx];
                loop.Add(cur);
                if (cur.WeldB == startWeld)
                {
                    closed = true;
                    break;
                }

                curIdx = -1;
                if (adjFromWeld.TryGetValue(cur.WeldB, out List<int> nextList))
                {
                    for (int k = 0; k < nextList.Count; k++)
                    {
                        int cand = nextList[k];
                        if (!edgeUsed[cand])
                        {
                            curIdx = cand;
                            break;
                        }
                    }
                }
            }

            if (!closed || loop.Count < 8) continue;

            // Yopiq halqa haqiqatan ham yelka/yuqori bilak yengiga tegishli ekanini suyak og'irligi va yo'nalishi bilan tekshiramiz:
            Vector3 loopCenter = Vector3.zero;
            Vector3 inCenter = Vector3.zero;
            float leftWeightSum = 0f;
            float rightWeightSum = 0f;

            for (int k = 0; k < loop.Count; k++)
            {
                BoundaryEdgeInfo e = loop[k];
                loopCenter += srcVerts[e.OrigA];
                inCenter += srcVerts[e.OrigThird];
                leftWeightSum += GetBoneMaskWeight(srcWeights[e.OrigA], proxLeftMask);
                rightWeightSum += GetBoneMaskWeight(srcWeights[e.OrigA], proxRightMask);
            }

            float invN = 1f / loop.Count;
            loopCenter *= invN;
            inCenter *= invN;
            float avgProxWeight = (leftWeightSum + rightWeightSum) * invN;
            if (avgProxWeight < 0.35f) continue;

            Vector3 outVec = loopCenter - inCenter;
            if (outVec.sqrMagnitude < 1e-8f) continue;
            Vector3 outDir = outVec.normalized;

            bool isLeftLoop = leftWeightSum >= rightWeightSum;
            if (isLeftLoop && hasDirL && Vector3.Dot(outDir, shoulderDirL) < 0.10f) continue;
            if (!isLeftLoop && hasDirR && Vector3.Dot(outDir, shoulderDirR) < 0.10f) continue;

            float rad = 0f;
            for (int k = 0; k < loop.Count; k++)
            {
                rad += Vector3.Distance(srcVerts[loop[k].OrigA], loopCenter);
            }
            rad *= invN;
            if (rad < boundsDiag * 0.010f) continue;

            sleeveLoops.Add(loop);
        }

        if (sleeveLoops.Count == 0) return false;

        // 3. Har bir ochiq yeng uchini ortiqcha uzaytirmasdan, o'z joyida ichkariga bukilgan zich qopqoq bilan yopamiz:
        Vector3[] srcNorms = src.normals;
        Vector4[] srcTangs = src.tangents;
        Vector2[] srcUv = src.uv;
        Vector2[] srcUv2 = src.uv2;
        Color32[] srcCols = src.colors32;

        bool hasNorms = srcNorms != null && srcNorms.Length == origCount;
        bool hasTangs = srcTangs != null && srcTangs.Length == origCount;
        bool hasUv = srcUv != null && srcUv.Length == origCount;
        bool hasUv2 = srcUv2 != null && srcUv2.Length == origCount;
        bool hasCols = srcCols != null && srcCols.Length == origCount;

        List<Vector3> outVerts = new List<Vector3>(origCount + 256);
        outVerts.AddRange(srcVerts);
        List<Vector3> outNorms = hasNorms ? new List<Vector3>(origCount + 256) : null;
        if (hasNorms) outNorms.AddRange(srcNorms);
        List<Vector4> outTangs = hasTangs ? new List<Vector4>(origCount + 256) : null;
        if (hasTangs) outTangs.AddRange(srcTangs);
        List<Vector2> outUv = hasUv ? new List<Vector2>(origCount + 256) : null;
        if (hasUv) outUv.AddRange(srcUv);
        List<Vector2> outUv2 = hasUv2 ? new List<Vector2>(origCount + 256) : null;
        if (hasUv2) outUv2.AddRange(srcUv2);
        List<Color32> outCols = hasCols ? new List<Color32>(origCount + 256) : null;
        if (hasCols) outCols.AddRange(srcCols);
        List<BoneWeight> outWeights = new List<BoneWeight>(origCount + 256);
        outWeights.AddRange(srcWeights);

        float[] ringStepMults = { 0.02f };
        float[] ringRadialScales = { 0.85f };

        for (int li = 0; li < sleeveLoops.Count; li++)
        {
            List<BoundaryEdgeInfo> loop = sleeveLoops[li];
            Vector3 loopCenter = Vector3.zero;
            Vector3 inCenter = Vector3.zero;
            for (int k = 0; k < loop.Count; k++)
            {
                loopCenter += srcVerts[loop[k].OrigA];
                inCenter += srcVerts[loop[k].OrigThird];
            }
            float invN = 1f / loop.Count;
            loopCenter *= invN;
            inCenter *= invN;
            Vector3 outDir = (loopCenter - inCenter).normalized;

            float rad = 0f;
            for (int k = 0; k < loop.Count; k++)
            {
                rad += Vector3.Distance(srcVerts[loop[k].OrigA], loopCenter);
            }
            rad *= invN;

            int[] prevEdgeA = new int[loop.Count];
            int[] prevEdgeB = new int[loop.Count];
            for (int k = 0; k < loop.Count; k++)
            {
                prevEdgeA[k] = loop[k].OrigA;
                prevEdgeB[k] = loop[k].OrigB;
            }
            Vector3 prevCenter = loopCenter;

            for (int r = 0; r < ringStepMults.Length; r++)
            {
                float dist = rad * ringStepMults[r];
                float rScale = ringRadialScales[r];
                Vector3 ringCenter = loopCenter + outDir * dist;
                Dictionary<int, int> vertMap = new Dictionary<int, int>(loop.Count * 2);

                int[] curEdgeA = new int[loop.Count];
                int[] curEdgeB = new int[loop.Count];

                for (int k = 0; k < loop.Count; k++)
                {
                    int srcA = loop[k].OrigA;
                    int srcB = loop[k].OrigB;

                    curEdgeA[k] = GetOrCreateExtrudedVert(
                        srcA, loopCenter, ringCenter, outDir, rScale, r == ringStepMults.Length - 1,
                        vertMap, outVerts, outNorms, outTangs, outUv, outUv2, outCols, outWeights);
                    curEdgeB[k] = GetOrCreateExtrudedVert(
                        srcB, loopCenter, ringCenter, outDir, rScale, r == ringStepMults.Length - 1,
                        vertMap, outVerts, outNorms, outTangs, outUv, outUv2, outCols, outWeights);

                    int a0 = prevEdgeA[k];
                    int b0 = prevEdgeB[k];
                    int a1 = curEdgeA[k];
                    int b1 = curEdgeB[k];

                    Vector3 expectedOut = (0.5f * (outVerts[a0] + outVerts[b0]) - prevCenter).normalized;
                    if (expectedOut.sqrMagnitude < 1e-6f) expectedOut = Vector3.up;

                    List<int> dstTris = subTris[loop[k].Submesh];
                    AddOrientedTriangle(dstTris, outVerts, b0, a0, a1, expectedOut);
                    AddOrientedTriangle(dstTris, outVerts, b0, a1, b1, expectedOut);
                }

                prevEdgeA = curEdgeA;
                prevEdgeB = curEdgeB;
                prevCenter = ringCenter;
            }

            // Oxirgi halqani ichkariga tortib to'liq yopuvchi qopqoq (UV cho'zilib chiziq chiqarmasligi uchun har bir qirraga o'z UV markazi):
            Vector3 capPos = loopCenter - outDir * (rad * 0.10f);
            for (int k = 0; k < loop.Count; k++)
            {
                int a = prevEdgeA[k];
                int b = prevEdgeB[k];
                int capVertIdx = outVerts.Count;
                outVerts.Add(capPos);
                if (hasNorms) outNorms.Add(outDir);
                if (hasTangs) outTangs.Add(outTangs[a]);
                if (hasUv) outUv.Add(0.5f * (outUv[a] + outUv[b]));
                if (hasUv2) outUv2.Add(0.5f * (outUv2[a] + outUv2[b]));
                if (hasCols) outCols.Add(new Color32(34, 32, 28, 255));
                outWeights.Add(outWeights[a]);

                List<int> dstTris = subTris[loop[k].Submesh];
                AddOrientedTriangle(dstTris, outVerts, a, b, capVertIdx, outDir);
            }
        }

        extended = Instantiate(src);
        if (outVerts.Count > 65000) extended.indexFormat = IndexFormat.UInt32;
        extended.SetVertices(outVerts);
        if (hasNorms) extended.SetNormals(outNorms);
        if (hasTangs) extended.SetTangents(outTangs);
        if (hasUv) extended.SetUVs(0, outUv);
        if (hasUv2) extended.SetUVs(1, outUv2);
        if (hasCols) extended.SetColors(outCols);
        extended.boneWeights = outWeights.ToArray();
        extended.bindposes = bindPoses;
        extended.subMeshCount = subCount;
        for (int sub = 0; sub < subCount; sub++)
        {
            extended.SetTriangles(subTris[sub], sub, true);
        }
        extended.name = src.name + "_SleevesSealed";
        extended.RecalculateBounds();
        SealedSleeveMeshCache[src] = extended;
        return true;
    }

    private static void AccumulateEdge(
        int origA,
        int origB,
        int origThird,
        int weldA,
        int weldB,
        int submesh,
        Dictionary<ulong, int> edgeLookup,
        List<BoundaryEdgeInfo> allEdges)
    {
        uint lo = (uint)(weldA < weldB ? weldA : weldB);
        uint hi = (uint)(weldA < weldB ? weldB : weldA);
        ulong key = ((ulong)lo << 32) | hi;
        if (edgeLookup.TryGetValue(key, out int idx))
        {
            BoundaryEdgeInfo be = allEdges[idx];
            be.Count++;
            allEdges[idx] = be;
        }
        else
        {
            edgeLookup[key] = allEdges.Count;
            allEdges.Add(new BoundaryEdgeInfo
            {
                OrigA = origA,
                OrigB = origB,
                OrigThird = origThird,
                WeldA = weldA,
                WeldB = weldB,
                Submesh = submesh,
                Count = 1
            });
        }
    }

    private static int GetOrCreateExtrudedVert(
        int srcIdx,
        Vector3 loopCenter,
        Vector3 ringCenter,
        Vector3 outDir,
        float radialScale,
        bool isLastRing,
        Dictionary<int, int> vertMap,
        List<Vector3> outVerts,
        List<Vector3> outNorms,
        List<Vector4> outTangs,
        List<Vector2> outUv,
        List<Vector2> outUv2,
        List<Color32> outCols,
        List<BoneWeight> outWeights)
    {
        if (vertMap.TryGetValue(srcIdx, out int existing)) return existing;

        Vector3 radial = outVerts[srcIdx] - loopCenter;
        Vector3 newPos = ringCenter + radial * radialScale;
        int newIdx = outVerts.Count;
        outVerts.Add(newPos);

        if (outNorms != null)
        {
            Vector3 radN = radial.sqrMagnitude > 1e-8f ? radial.normalized : outNorms[srcIdx];
            Vector3 n = isLastRing
                ? Vector3.Slerp(radN, outDir, 0.45f).normalized
                : Vector3.Slerp(outNorms[srcIdx], radN, 0.35f).normalized;
            outNorms.Add(n);
        }
        if (outTangs != null) outTangs.Add(outTangs[srcIdx]);
        if (outUv != null) outUv.Add(outUv[srcIdx]);
        if (outUv2 != null) outUv2.Add(outUv2[srcIdx]);
        if (outCols != null) outCols.Add(outCols[srcIdx]);
        outWeights.Add(outWeights[srcIdx]);

        vertMap[srcIdx] = newIdx;
        return newIdx;
    }

    private static void AddOrientedTriangle(List<int> tris, List<Vector3> verts, int i0, int i1, int i2, Vector3 expectedNormal)
    {
        Vector3 cr = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
        if (Vector3.Dot(cr, expectedNormal) >= 0f)
        {
            tris.Add(i0);
            tris.Add(i1);
            tris.Add(i2);
        }
        else
        {
            tris.Add(i0);
            tris.Add(i2);
            tris.Add(i1);
        }
    }

    private static float GetBoneMaskWeight(BoneWeight bw, bool[] mask)
    {
        float w = 0f;
        if (bw.boneIndex0 >= 0 && bw.boneIndex0 < mask.Length && mask[bw.boneIndex0]) w += bw.weight0;
        if (bw.boneIndex1 >= 0 && bw.boneIndex1 < mask.Length && mask[bw.boneIndex1]) w += bw.weight1;
        if (bw.boneIndex2 >= 0 && bw.boneIndex2 < mask.Length && mask[bw.boneIndex2]) w += bw.weight2;
        if (bw.boneIndex3 >= 0 && bw.boneIndex3 < mask.Length && mask[bw.boneIndex3]) w += bw.weight3;
        return w;
    }

    /// <summary>
    /// Qo'l SkinnedMeshRenderer meshidan kamera near-plane'ni kesib uchburchak chiqaradigan
    /// proksimal yelka yeng qirralarini (UpArm_L/UpArm_R orqa qismi) olib tashlaydi.
    /// </summary>
    public static bool TryTrimUpperArmShoulderTriangles(Mesh src, Transform[] bones, out Mesh cleaned)
    {
        cleaned = null;
        if (src == null || !src.isReadable || bones == null) return false;

        Matrix4x4[] bindPoses = src.bindposes;
        BoneWeight[] weights = src.boneWeights;
        Vector3[] verts = src.vertices;
        if (bindPoses == null || weights == null || verts == null) return false;
        if (bones.Length != bindPoses.Length || weights.Length != verts.Length) return false;

        int upL = -1, foreL = -1, upR = -1, foreR = -1;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            string n = bones[i].name;
            if (n.IndexOf("UpArm_L", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("upperarm_L.L", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("UpperArm_L", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                upL = i;
            }
            else if (string.Equals(n, "Arm_L", StringComparison.OrdinalIgnoreCase) ||
                     n.IndexOf("Forearm_L", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("lowerarm_L.L", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("LowerArm_L", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                foreL = i;
            }
            else if (n.IndexOf("UpArm_R", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("upperarm_L.R", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("UpperArm_R", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                upR = i;
            }
            else if (string.Equals(n, "Arm_R", StringComparison.OrdinalIgnoreCase) ||
                     n.IndexOf("Forearm_R", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("lowerarm_L.R", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("LowerArm_R", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                foreR = i;
            }
        }

        bool hasL = upL >= 0 && foreL >= 0;
        bool hasR = upR >= 0 && foreR >= 0;
        if (!hasL && !hasR) return false;

        Vector3 upOriginL = hasL ? (Vector3)bindPoses[upL].inverse.GetColumn(3) : Vector3.zero;
        Vector3 dirL = hasL ? ((Vector3)bindPoses[foreL].inverse.GetColumn(3) - upOriginL) : Vector3.forward;
        float lenSqL = hasL ? Mathf.Max(0.0001f, dirL.sqrMagnitude) : 1f;

        Vector3 upOriginR = hasR ? (Vector3)bindPoses[upR].inverse.GetColumn(3) : Vector3.zero;
        Vector3 dirR = hasR ? ((Vector3)bindPoses[foreR].inverse.GetColumn(3) - upOriginR) : Vector3.forward;
        float lenSqR = hasR ? Mathf.Max(0.0001f, dirR.sqrMagnitude) : 1f;

        bool[] cullVert = new bool[verts.Length];
        for (int v = 0; v < verts.Length; v++)
        {
            BoneWeight bw = weights[v];
            if (hasL && GetBoneWeightFor(bw, upL) >= 0.35f)
            {
                float t = Vector3.Dot(verts[v] - upOriginL, dirL) / lenSqL;
                if (t < 0.24f) cullVert[v] = true;
            }
            if (hasR && GetBoneWeightFor(bw, upR) >= 0.35f)
            {
                float t = Vector3.Dot(verts[v] - upOriginR, dirR) / lenSqR;
                if (t < 0.24f) cullVert[v] = true;
            }
        }

        cleaned = Instantiate(src);
        bool anyRemoved = false;
        int totalOrig = 0;
        int totalKept = 0;
        for (int sub = 0; sub < cleaned.subMeshCount; sub++)
        {
            int[] tris = cleaned.GetTriangles(sub);
            totalOrig += tris.Length;
            var kept = new List<int>(tris.Length);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                if (cullVert[a] || cullVert[b] || cullVert[c])
                {
                    anyRemoved = true;
                    continue;
                }
                kept.Add(a);
                kept.Add(b);
                kept.Add(c);
            }
            totalKept += kept.Count;
            if (kept.Count < tris.Length)
            {
                cleaned.SetTriangles(kept, sub);
            }
        }

        if (!anyRemoved || totalOrig == 0 || totalKept < totalOrig / 4)
        {
            DestroyImmediate(cleaned);
            cleaned = null;
            return false;
        }

        cleaned.name = src.name + "_ArmsClean";
        cleaned.RecalculateBounds();
        return true;
    }

    private static float GetBoneWeightFor(BoneWeight bw, int boneIdx)
    {
        float w = 0f;
        if (bw.boneIndex0 == boneIdx) w += bw.weight0;
        if (bw.boneIndex1 == boneIdx) w += bw.weight1;
        if (bw.boneIndex2 == boneIdx) w += bw.weight2;
        if (bw.boneIndex3 == boneIdx) w += bw.weight3;
        return w;
    }
}
