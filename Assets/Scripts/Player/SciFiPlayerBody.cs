using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Yengil Sci-Fi askar tanasi (Placeholder Rig — 11 ta koliderisiz primitiv va 4 ta umumiy material).
/// 3-shaxsda yurish/yugurish/cho'kkalash/sakrash harakatlarini jonli ko'rsatadi; keyinchalik haqiqiy 3D modelga oson almashtiriladi.
/// </summary>
public class SciFiPlayerBody : MonoBehaviour
{
    public Renderer[] BodyRenderers { get; private set; }

    private PlayerMovement movement;
    private Transform hipsPivot;
    private Transform torsoPivot;
    private Transform headPivot;
    private Transform leftArmPivot;
    private Transform rightArmPivot;
    private Transform leftLegPivot;
    private Transform rightLegPivot;

    private float animPhase;
    private float currentHipY = 0.88f;
    private float currentTorsoLean;

    private static Material armorMat;
    private static Material jointMat;
    private static Material visorMat;
    private static Material trimMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        armorMat = null;
        jointMat = null;
        visorMat = null;
        trimMat = null;
    }

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        EnsureMaterials();
        BuildTrooperRig();
    }

    void Update()
    {
        if (movement == null || hipsPivot == null) return;

        float dt = Time.deltaTime;
        float speed = movement.CurrentSpeed;
        bool grounded = movement.IsGrounded;
        bool crouching = movement.IsCrouching;
        bool sprinting = movement.IsSprinting;

        // Cho'kkalganda son bo'g'imi silliq pastga tushadi:
        float targetHipY = crouching ? 0.62f : 0.88f;
        currentHipY = Mathf.Lerp(currentHipY, targetHipY, dt * 12f);
        hipsPivot.localPosition = new Vector3(0f, currentHipY, 0f);

        // Yugurganda va cho'kkalganda gavda biroz oldinga egiladi:
        float targetLean = crouching ? 16f : (sprinting ? 10f : (speed > 0.4f ? 4f : 0f));
        currentTorsoLean = Mathf.Lerp(currentTorsoLean, targetLean, dt * 10f);
        torsoPivot.localRotation = Quaternion.Euler(currentTorsoLean, 0f, 0f);

        // Bosh kamera burchagiga qarab yuqori/pastga qaraydi:
        float headPitch = Mathf.Clamp(movement.LookPitch * 0.45f, -28f, 28f);
        headPivot.localRotation = Quaternion.Euler(headPitch, 0f, 0f);

        float legAngle = 0f;
        float armAngle = 0f;

        if (!grounded)
        {
            // Havoda sakrash holati:
            leftLegPivot.localRotation = Quaternion.Slerp(leftLegPivot.localRotation, Quaternion.Euler(-24f, 0f, 0f), dt * 10f);
            rightLegPivot.localRotation = Quaternion.Slerp(rightLegPivot.localRotation, Quaternion.Euler(18f, 0f, 0f), dt * 10f);
            leftArmPivot.localRotation = Quaternion.Slerp(leftArmPivot.localRotation, Quaternion.Euler(16f, 0f, -12f), dt * 10f);
            rightArmPivot.localRotation = Quaternion.Slerp(rightArmPivot.localRotation, Quaternion.Euler(-18f, 0f, 12f), dt * 10f);
            return;
        }

        if (speed > 0.35f)
        {
            float freq = sprinting ? 13f : (crouching ? 6.5f : 9.2f);
            animPhase += dt * freq;
            float swingAmp = sprinting ? 46f : (crouching ? 20f : 28f);
            float sinVal = Mathf.Sin(animPhase);
            legAngle = sinVal * swingAmp;
            armAngle = sinVal * (swingAmp * 0.78f);
        }
        else
        {
            animPhase += dt * 1.8f;
            armAngle = Mathf.Sin(animPhase) * 2.2f;
        }

        float crouchLegSpread = crouching ? 12f : 0f;
        leftLegPivot.localRotation = Quaternion.Slerp(leftLegPivot.localRotation, Quaternion.Euler(legAngle - crouchLegSpread, 0f, 0f), dt * 14f);
        rightLegPivot.localRotation = Quaternion.Slerp(rightLegPivot.localRotation, Quaternion.Euler(-legAngle + crouchLegSpread, 0f, 0f), dt * 14f);
        leftArmPivot.localRotation = Quaternion.Slerp(leftArmPivot.localRotation, Quaternion.Euler(-armAngle, 0f, -4f), dt * 14f);
        rightArmPivot.localRotation = Quaternion.Slerp(rightArmPivot.localRotation, Quaternion.Euler(armAngle, 0f, 4f), dt * 14f);
    }

    private void BuildTrooperRig()
    {
        List<Renderer> renderers = new List<Renderer>(12);

        GameObject root = new GameObject("VisualBodyRoot");
        root.transform.SetParent(transform, false);

        hipsPivot = CreatePivot("HipsPivot", root.transform, new Vector3(0f, 0.88f, 0f));
        torsoPivot = CreatePivot("TorsoPivot", hipsPivot, Vector3.zero);
        headPivot = CreatePivot("HeadPivot", torsoPivot, new Vector3(0f, 0.62f, 0f));
        leftArmPivot = CreatePivot("LeftArmPivot", torsoPivot, new Vector3(-0.33f, 0.48f, 0f));
        rightArmPivot = CreatePivot("RightArmPivot", torsoPivot, new Vector3(0.33f, 0.48f, 0f));
        leftLegPivot = CreatePivot("LeftLegPivot", hipsPivot, new Vector3(-0.14f, 0f, 0f));
        rightLegPivot = CreatePivot("RightLegPivot", hipsPivot, new Vector3(0.14f, 0f, 0f));

        // Oyoqlar (oyoq tagi local y = 0 da):
        CreatePart("LeftLeg", leftLegPivot, new Vector3(0f, -0.44f, 0f), new Vector3(0.17f, 0.88f, 0.19f), jointMat, renderers);
        CreatePart("RightLeg", rightLegPivot, new Vector3(0f, -0.44f, 0f), new Vector3(0.17f, 0.88f, 0.19f), jointMat, renderers);

        // Ko'krak zirhi, ryukzak va neon ko'krak chizig'i:
        CreatePart("ChestArmor", torsoPivot, new Vector3(0f, 0.30f, 0f), new Vector3(0.48f, 0.54f, 0.28f), armorMat, renderers);
        CreatePart("BackpackCore", torsoPivot, new Vector3(0f, 0.32f, -0.18f), new Vector3(0.30f, 0.38f, 0.14f), jointMat, renderers);
        CreatePart("ChestNeonStrip", torsoPivot, new Vector3(0f, 0.34f, 0.15f), new Vector3(0.24f, 0.08f, 0.03f), trimMat, renderers);

        // Shlem va oldi ko'k vizor (+Z yo'nalishda):
        CreatePart("Helmet", headPivot, new Vector3(0f, 0.13f, 0f), new Vector3(0.27f, 0.28f, 0.29f), armorMat, renderers);
        CreatePart("Visor", headPivot, new Vector3(0f, 0.14f, 0.14f), new Vector3(0.22f, 0.09f, 0.04f), visorMat, renderers);

        // Yelkalar va qo'llar:
        CreatePart("LeftShoulder", leftArmPivot, Vector3.zero, new Vector3(0.17f, 0.15f, 0.19f), armorMat, renderers);
        CreatePart("LeftArm", leftArmPivot, new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.50f, 0.13f), jointMat, renderers);
        CreatePart("RightShoulder", rightArmPivot, Vector3.zero, new Vector3(0.17f, 0.15f, 0.19f), armorMat, renderers);
        CreatePart("RightArm", rightArmPivot, new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.50f, 0.13f), jointMat, renderers);

        BodyRenderers = renderers.ToArray();
    }

    private static Transform CreatePivot(string name, Transform parent, Vector3 localPos)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        return obj.transform;
    }

    private static void CreatePart(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, List<Renderer> renderers)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = scale;

        Collider col = obj.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer r = obj.GetComponent<Renderer>();
        if (r != null)
        {
            if (mat != null) r.sharedMaterial = mat;
            renderers.Add(r);
        }
    }

    private static void EnsureMaterials()
    {
        if (armorMat != null) return;

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        armorMat = CreateMat(litShader, new Color(0.82f, 0.87f, 0.94f), 0.35f, 0.62f, false, Color.black);
        jointMat = CreateMat(litShader, new Color(0.14f, 0.17f, 0.22f), 0.45f, 0.45f, false, Color.black);
        visorMat = CreateMat(litShader, new Color(0.12f, 0.92f, 1.0f), 0.10f, 0.90f, true, new Color(0.25f, 2.0f, 2.5f));
        trimMat = CreateMat(litShader, new Color(0.15f, 0.88f, 1.0f), 0.10f, 0.85f, true, new Color(0.2f, 1.5f, 2.0f));
    }

    private static Material CreateMat(Shader shader, Color baseColor, float metallic, float smoothness, bool emissive, Color emissionColor)
    {
        Material mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (emissive && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
        }

        return mat;
    }
}
