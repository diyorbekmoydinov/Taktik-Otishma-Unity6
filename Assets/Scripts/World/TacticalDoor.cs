using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Harbiy xona eshigi — [E] tugmasi bilan ikki yonga surilib ochilib-yopiladi (smoothstep + 3D metallik ovoz).
/// </summary>
public class TacticalDoor : MonoBehaviour
{
    public static readonly List<TacticalDoor> AllDoors = new List<TacticalDoor>(12);

    [Header("Eshik qismlari")]
    public Transform hingePivot;
    public Transform rightLeaf;
    public Renderer statusStripRenderer;
    public Renderer secondaryStatusStripRenderer;
    public float slideDistance = 1.44f;
    public float slideDuration = 0.55f;

    public bool IsOpen { get; private set; }
    public Vector3 InteractionPoint => transform.TransformPoint(new Vector3(0f, 1.25f, 0f));

    private AudioSource spatialAudio;
    private Material stripMatInstance;
    private Material secondaryStripMatInstance;
    private Vector3 leftClosedPos;
    private Vector3 rightClosedPos;
    private bool positionsCaptured;
    private float openProgress;
    private float targetProgress;
    private bool isAnimating;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AllDoors.Clear();
    }

    void Awake()
    {
        spatialAudio = gameObject.AddComponent<AudioSource>();
        spatialAudio.playOnAwake = false;
        spatialAudio.spatialBlend = 1.0f;
        spatialAudio.minDistance = 3.5f;
        spatialAudio.maxDistance = 34f;
        spatialAudio.rolloffMode = AudioRolloffMode.Linear;
    }

    void Start()
    {
        CaptureClosedPositions();
        EnsureStripMaterials();
        ApplyStatusColor(IsOpen);
    }

    public void ConfigureSlidingDoor(
        Transform left,
        Transform right,
        float travelDistance,
        Renderer strip1,
        Renderer strip2)
    {
        hingePivot = left;
        rightLeaf = right;
        slideDistance = Mathf.Max(0.2f, travelDistance);
        statusStripRenderer = strip1;
        secondaryStatusStripRenderer = strip2;
        positionsCaptured = false;
        CaptureClosedPositions();
        EnsureStripMaterials();
        ApplyStatusColor(IsOpen);
    }

    private void CaptureClosedPositions()
    {
        if (positionsCaptured) return;
        if (hingePivot != null) leftClosedPos = hingePivot.localPosition;
        if (rightLeaf != null) rightClosedPos = rightLeaf.localPosition;
        positionsCaptured = true;
    }

    private void EnsureStripMaterials()
    {
        if (stripMatInstance == null && statusStripRenderer != null && statusStripRenderer.sharedMaterial != null)
        {
            stripMatInstance = new Material(statusStripRenderer.sharedMaterial);
            statusStripRenderer.sharedMaterial = stripMatInstance;
        }
        if (secondaryStripMatInstance == null && secondaryStatusStripRenderer != null && secondaryStatusStripRenderer.sharedMaterial != null)
        {
            secondaryStripMatInstance = new Material(secondaryStatusStripRenderer.sharedMaterial);
            secondaryStatusStripRenderer.sharedMaterial = secondaryStripMatInstance;
        }
    }

    void OnEnable()
    {
        if (!AllDoors.Contains(this))
        {
            AllDoors.Add(this);
        }
    }

    void OnDisable()
    {
        AllDoors.Remove(this);
    }

    void OnDestroy()
    {
        if (stripMatInstance != null)
        {
            Destroy(stripMatInstance);
        }
        if (secondaryStripMatInstance != null)
        {
            Destroy(secondaryStripMatInstance);
        }
    }

    public void Toggle(Vector3 actorWorldPos)
    {
        SetDoorState(!IsOpen);
    }

    public void OpenFromBot(Vector3 botWorldPos)
    {
        if (IsOpen) return;
        SetDoorState(true);
    }

    private void SetDoorState(bool open)
    {
        CaptureClosedPositions();
        EnsureStripMaterials();
        IsOpen = open;
        targetProgress = open ? 1f : 0f;
        isAnimating = true;
        ApplyStatusColor(open);
        PlayDoorSound(open);
    }

    private void PlayDoorSound(bool opening)
    {
        if (spatialAudio == null) return;
        spatialAudio.pitch = Random.Range(0.95f, 1.04f);
        spatialAudio.PlayOneShot(TacticalAudioBank.GetDoorOpenClip(opening), 0.96f);
    }

    private void ApplyStatusColor(bool open)
    {
        Color c = open ? new Color(0.22f, 0.88f, 0.42f) : new Color(0.96f, 0.42f, 0.14f);
        Color em = open ? new Color(0.28f, 1.50f, 0.55f) : new Color(1.75f, 0.50f, 0.14f);
        ApplyMatColor(stripMatInstance, c, em);
        ApplyMatColor(secondaryStripMatInstance, c, em);
    }

    private static void ApplyMatColor(Material mat, Color c, Color em)
    {
        if (mat == null) return;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", em);
        }
    }

    void Update()
    {
        if (!isAnimating) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        openProgress = Mathf.MoveTowards(openProgress, targetProgress, dt / Mathf.Max(0.1f, slideDuration));
        float eased = openProgress * openProgress * (3f - 2f * openProgress);

        if (hingePivot != null && rightLeaf != null)
        {
            hingePivot.localPosition = leftClosedPos + new Vector3(-slideDistance * eased, 0f, 0f);
            rightLeaf.localPosition = rightClosedPos + new Vector3(slideDistance * eased, 0f, 0f);
        }
        else if (hingePivot != null)
        {
            hingePivot.localPosition = leftClosedPos + new Vector3(slideDistance * eased, 0f, 0f);
        }

        if (Mathf.Abs(openProgress - targetProgress) < 0.001f)
        {
            openProgress = targetProgress;
            float finalEased = openProgress * openProgress * (3f - 2f * openProgress);
            if (hingePivot != null && rightLeaf != null)
            {
                hingePivot.localPosition = leftClosedPos + new Vector3(-slideDistance * finalEased, 0f, 0f);
                rightLeaf.localPosition = rightClosedPos + new Vector3(slideDistance * finalEased, 0f, 0f);
            }
            else if (hingePivot != null)
            {
                hingePivot.localPosition = leftClosedPos + new Vector3(slideDistance * finalEased, 0f, 0f);
            }
            isAnimating = false;
        }
    }
}
