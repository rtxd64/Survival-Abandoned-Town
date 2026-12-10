using UnityEngine;

/// <summary>Third-person movement for the survivor in Zombie Outbreak District.</summary>
[RequireComponent(typeof(CharacterController))]
public sealed class SurvivalPlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4.8f;
    [SerializeField] private float runSpeed = 7.2f;
    [SerializeField] private float crouchSpeed = 2.35f;
    [SerializeField] private float crawlSpeed = 1.15f;
    [SerializeField] private float jumpHeight = 1.25f;
    [SerializeField] private float gravity = -22f;
    [SerializeField] private float movementSharpness = 14f;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 2.2f;
    [SerializeField] private float minimumPitch = -35f;
    [SerializeField] private float maximumPitch = 70f;
    public Transform cameraPivot;

    [Header("Stance")]
    [SerializeField] private float standingHeight = 1.8f;
    [SerializeField] private float crouchingHeight = 1.18f;
    [SerializeField] private float crawlingHeight = 0.72f;
    [SerializeField] private float stanceSharpness = 9f;
    public Transform visualRoot;
    public Transform leftArm;
    public Transform rightArm;
    public Transform leftLeg;
    public Transform rightLeg;

    private CharacterController characterController;
    private Vector3 horizontalVelocity;
    private float verticalVelocity;
    private float yaw;
    private float pitch = 8f;
    private float targetHeight;
    private bool cursorReleased;
    private Quaternion leftArmRest;
    private Quaternion rightArmRest;
    private Quaternion leftLegRest;
    private Quaternion rightLegRest;

    private enum Stance { Standing, Crouching, Crawling }
    private Stance currentStance = Stance.Standing;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        yaw = transform.eulerAngles.y;
        targetHeight = standingHeight;
        if (cameraPivot == null)
        {
            var pivot = new GameObject("Camera Pivot");
            pivot.transform.SetParent(transform, false);
            cameraPivot = pivot.transform;
            cameraPivot.localPosition = Vector3.up * 1.55f;
        }
        if (visualRoot == null)
        {
            var visuals = new GameObject("Survivor Visual");
            visuals.transform.SetParent(transform, false);
            visualRoot = visuals.transform;
        }
        leftArmRest = leftArm != null ? leftArm.localRotation : Quaternion.identity;
        rightArmRest = rightArm != null ? rightArm.localRotation : Quaternion.identity;
        leftLegRest = leftLeg != null ? leftLeg.localRotation : Quaternion.identity;
        rightLegRest = rightLeg != null ? rightLeg.localRotation : Quaternion.identity;
        LockCursor();
    }

    private void Update()
    {
        HandleCursor();
        ReadLook();
        ReadMovement();
        UpdateStance();
        AnimateLimbs();
    }

    private void ReadLook()
    {
        if (cursorReleased || cameraPivot == null) return;
        yaw += Input.GetAxisRaw("Mouse X") * mouseSensitivity;
        pitch -= Input.GetAxisRaw("Mouse Y") * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, minimumPitch, maximumPitch);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void ReadMovement()
    {
        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        input = Vector2.ClampMagnitude(input, 1f);

        bool wantsCrawl = Input.GetKey(KeyCode.C);
        bool wantsCrouch = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        currentStance = wantsCrawl ? Stance.Crawling : wantsCrouch ? Stance.Crouching : Stance.Standing;
        targetHeight = currentStance == Stance.Crawling ? crawlingHeight :
                       currentStance == Stance.Crouching ? crouchingHeight : standingHeight;

        bool running = currentStance == Stance.Standing &&
                       (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        float speed = currentStance == Stance.Crawling ? crawlSpeed :
                      currentStance == Stance.Crouching ? crouchSpeed :
                      running ? runSpeed : walkSpeed;

        Vector3 wishDirection = transform.right * input.x + transform.forward * input.y;
        Vector3 targetVelocity = wishDirection * speed;
        horizontalVelocity = Vector3.Lerp(horizontalVelocity, targetVelocity, 1f - Mathf.Exp(-movementSharpness * Time.deltaTime));

        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        if (currentStance == Stance.Standing && characterController.isGrounded && Input.GetKeyDown(KeyCode.Space))
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        verticalVelocity += gravity * Time.deltaTime;

        characterController.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    private void UpdateStance()
    {
        float desiredHeight = targetHeight;
        if (desiredHeight > characterController.height && !HasHeadRoom(desiredHeight))
            desiredHeight = characterController.height;

        float nextHeight = Mathf.MoveTowards(characterController.height, desiredHeight, stanceSharpness * Time.deltaTime);
        characterController.height = nextHeight;
        characterController.center = Vector3.up * (nextHeight * 0.5f);

        if (cameraPivot != null)
        {
            float cameraHeight = currentStance == Stance.Crawling ? 0.62f :
                                 currentStance == Stance.Crouching ? 1.02f : 1.55f;
            Vector3 p = cameraPivot.localPosition;
            p.y = Mathf.Lerp(p.y, cameraHeight, 1f - Mathf.Exp(-stanceSharpness * Time.deltaTime));
            cameraPivot.localPosition = p;
        }

        if (visualRoot != null)
        {
            bool crawling = currentStance == Stance.Crawling;
            Vector3 targetScale = new Vector3(1f, crawling ? 1f : currentStance == Stance.Crouching ? 0.72f : 1f, 1f);
            Vector3 targetPosition = crawling ? new Vector3(0f, 0.28f, 0.48f) : Vector3.zero;
            Quaternion targetRotation = crawling ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            float blend = 1f - Mathf.Exp(-stanceSharpness * Time.deltaTime);
            visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, targetScale, blend);
            visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, targetPosition, blend);
            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, targetRotation, blend);
        }
    }

    private bool HasHeadRoom(float height)
    {
        float radius = characterController.radius * 0.92f;
        Vector3 bottom = transform.position + Vector3.up * (radius + 0.03f);
        Vector3 top = transform.position + Vector3.up * (height - radius);
        Collider[] overlaps = Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlaps.Length; i++)
            if (overlaps[i] != characterController && !overlaps[i].transform.IsChildOf(transform))
                return false;
        return true;
    }

    private void AnimateLimbs()
    {
        float moveAmount = Mathf.Clamp01(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")).magnitude);
        bool crawling = currentStance == Stance.Crawling;
        float rate = Input.GetKey(KeyCode.LeftShift) ? 10f : 7f;
        float swing = crawling ? 0f : Mathf.Sin(Time.time * rate) * 25f * moveAmount;
        float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
        BlendLimb(leftArm, leftArmRest * Quaternion.Euler(swing * 0.65f, 0f, 0f), blend);
        BlendLimb(rightArm, rightArmRest * Quaternion.Euler(-swing * 0.65f, 0f, 0f), blend);
        BlendLimb(leftLeg, leftLegRest * Quaternion.Euler(-swing, 0f, 0f), blend);
        BlendLimb(rightLeg, rightLegRest * Quaternion.Euler(swing, 0f, 0f), blend);
    }

    private static void BlendLimb(Transform limb, Quaternion target, float blend)
    {
        if (limb != null) limb.localRotation = Quaternion.Slerp(limb.localRotation, target, blend);
    }

    private void HandleCursor()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            cursorReleased = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (cursorReleased && Input.GetMouseButtonDown(0))
        {
            LockCursor();
        }
    }

    private void LockCursor()
    {
        cursorReleased = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && !cursorReleased) LockCursor();
    }
}
