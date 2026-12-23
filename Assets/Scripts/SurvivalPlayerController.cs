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

    [Header("Survival")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float sprintDrainPerSecond = 22f;
    [SerializeField] private float staminaRecoveryPerSecond = 16f;
    [SerializeField] private float staminaRecoveryDelay = 1.1f;

    private float currentHealth = 100f;
    private float currentStamina = 100f;
    private float staminaRecoveryTimer;
    private float damageFlashUntil;
    private const float DamageFlashDuration = 0.22f;
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public float CurrentStamina => currentStamina;
    public float MaxStamina => maxStamina;
    public bool IsDead => currentHealth <= 0f;
    public bool IsSprinting { get; private set; }
    public bool IsRidingBicycle { get; private set; }
    public bool IsRidingMotorcycle { get; private set; }
    public bool IsDrivingVehicle { get; private set; }
    public Camera PlayerCamera => playerCamera;
    public float DamageFlash01 => damageFlashUntil > Time.unscaledTime
        ? Mathf.Clamp01((damageFlashUntil - Time.unscaledTime) / DamageFlashDuration)
        : 0f;

    public bool AddStaminaCapacity(float amount)
    {
        if (IsDead || amount <= 0f) return false;
        maxStamina += amount;
        currentStamina = Mathf.Min(maxStamina, currentStamina + amount);
        return true;
    }

    public bool AddHealthCapacity(float amount)
    {
        if (IsDead || amount <= 0f) return false;
        maxHealth += amount;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        return true;
    }

    // Called after inventory upgrades have been restored in a freshly loaded scene.
    public void RestoreSavedPlayer(Vector3 position, Quaternion rotation, float health, float stamina)
    {
        characterController.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        characterController.enabled = true;
        yaw = rotation.eulerAngles.y;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        currentHealth = Mathf.Clamp(health, 1f, maxHealth);
        currentStamina = Mathf.Clamp(stamina, 0f, maxStamina);
        staminaRecoveryTimer = 0f;
        damageFlashUntil = 0f;
    }

    public bool TryRecoverStamina(float amount)
    {
        if (IsDead || amount <= 0f || currentStamina >= maxStamina) return false;
        currentStamina = Mathf.Min(maxStamina, currentStamina + amount);
        return true;
    }

    public bool TryHeal(float amount)
    {
        if (IsDead || amount <= 0f || currentHealth >= maxHealth) return false;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        return true;
    }

    public void TakeDamage(float amount)
    {
        if (amount <= 0f || IsDead) return;
        currentHealth = Mathf.Max(0f, currentHealth - amount);
        damageFlashUntil = Time.unscaledTime + DamageFlashDuration;
        if (currentHealth <= 0f)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 2.2f;
    [SerializeField] private float minimumPitch = -35f;
    [SerializeField] private float maximumPitch = 70f;
    [SerializeField] private float minimumCameraDistance = 2.2f;
    [SerializeField] private float maximumCameraDistance = 8f;
    [SerializeField] private float zoomSensitivity = 6f;
    [SerializeField] private float zoomSharpness = 12f;
    private Camera playerCamera;
    private float targetCameraDistance;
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

    [Header("Forward roll")]
    [SerializeField, Min(0.2f)] private float rollDuration = 0.65f;
    [SerializeField, Min(0f)] private float rollSpeed = 9.5f;
    private float rollElapsed = -1f;
    private Vector3 rollDirection;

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
    private Transform heldKnife;
    private Transform sheathedKnife;
    private Transform knifeSheath;
    private BicycleRideController riddenBicycle;
    private bool visualWasActiveBeforeDriving;
    private Vector3 savedCameraLocalPosition;
    private Quaternion savedCameraLocalRotation;
    private Material knifeSteel;
    private Material knifeHandle;
    private Material knifeLeather;
    private bool knifeDrawn;
    private bool knifeTransitioning;
    private bool knifeTransitionDraw;
    private bool knifeHitApplied;
    private float knifeTransitionTime;
    private float knifeAttackTime;
    private float knifeAttackCooldown;
    private const float KnifeTransitionDuration = 0.38f;
    private const float KnifeAttackDuration = 0.48f;
    private const float KnifeAttackCooldown = 0.62f;
    private const float KnifeDamage = 35f;
    public bool KnifeDrawn => knifeDrawn;

    private enum Stance { Standing, Crouching, Crawling }
    private Stance currentStance = Stance.Standing;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        if (GetComponent<GameSaveController>() == null) gameObject.AddComponent<GameSaveController>();
        if (GetComponent<NpcMissionProgress>() == null) gameObject.AddComponent<NpcMissionProgress>();
        if (GetComponent<DayNightCycle>() == null) gameObject.AddComponent<DayNightCycle>();
        if (GetComponent<SurvivalAmbience>() == null) gameObject.AddComponent<SurvivalAmbience>();
        if (GetComponent<CraftingController>() == null) gameObject.AddComponent<CraftingController>();
        if (GetComponent<WorldMapController>() == null) gameObject.AddComponent<WorldMapController>();
        if (GetComponent<BaseBuildingController>() == null) gameObject.AddComponent<BaseBuildingController>();
        currentHealth = maxHealth;
        currentStamina = maxStamina;
        yaw = transform.eulerAngles.y;
        targetHeight = standingHeight;
        if (cameraPivot == null)
        {
            var pivot = new GameObject("Camera Pivot");
            pivot.transform.SetParent(transform, false);
            cameraPivot = pivot.transform;
            cameraPivot.localPosition = Vector3.up * 1.55f;
        }
        playerCamera = cameraPivot.GetComponentInChildren<Camera>(true);
        targetCameraDistance = playerCamera != null
            ? Mathf.Clamp(Mathf.Abs(playerCamera.transform.localPosition.z), minimumCameraDistance, maximumCameraDistance)
            : 4.2f;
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
        AttachHandToArm("Left Hand", leftArm);
        AttachHandToArm("Right Hand", rightArm);
        BuildKnife();
        LockCursor();
    }

    private void AttachHandToArm(string handName, Transform arm)
    {
        if (arm == null || visualRoot == null) return;
        Transform hand = visualRoot.Find(handName);
        if (hand == null) return;
        Vector3 handScale = hand.localScale;
        hand.SetParent(arm, false);
        float side = handName.StartsWith("Left") ? -1f : 1f;
        hand.localPosition = new Vector3(side * 0.18f, -1.10f, 0.09f);
        hand.localRotation = Quaternion.identity;
        Vector3 armScale = arm.localScale;
        hand.localScale = new Vector3(handScale.x / Mathf.Max(0.001f, armScale.x),
                                      handScale.y / Mathf.Max(0.001f, armScale.y),
                                      handScale.z / Mathf.Max(0.001f, armScale.z));
    }

    private void Update()
    {
        if (TryGetComponent<ZombieInventory>(out var inventory) && inventory.IsOpen)
        {
            IsSprinting = false;
            return;
        }
        HandleCursor();
        if (IsDrivingVehicle)
        {
            IsSprinting = false;
            return;
        }
        ReadLook();
        HandleCameraZoom();
        if (IsRidingBicycle)
        {
            IsSprinting = false;
            AnimateBicycleRiding(riddenBicycle != null ? Mathf.Abs(riddenBicycle.Speed) : 0f);
            UpdateKnife();
            return;
        }
        if (IsRidingMotorcycle)
        {
            IsSprinting = false;
            AnimateMotorcycleRiding();
            return;
        }
        if (!UpdateForwardRoll())
        {
            ReadMovement();
            UpdateStance();
            AnimateLimbs();
        }
        UpdateKnife();
    }

    public bool BeginBicycleRide(BicycleRideController bicycle)
    {
        if (bicycle == null || IsDead || IsRidingBicycle || IsRidingMotorcycle || IsDrivingVehicle) return false;
        IsRidingBicycle = true;
        riddenBicycle = bicycle;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        currentStance = Stance.Standing;
        targetHeight = standingHeight;
        characterController.height = 1.35f;
        characterController.center = new Vector3(0f, 0.68f, 0f);
        if (visualRoot != null)
        {
            visualRoot.localPosition = new Vector3(0f, 0.38f, -0.08f);
            visualRoot.localRotation = Quaternion.Euler(-7f, 0f, 0f);
            visualRoot.localScale = Vector3.one;
        }
        if (cameraPivot != null)
        {
            Vector3 pivot = cameraPivot.localPosition;
            pivot.y = 1.95f;
            cameraPivot.localPosition = pivot;
        }
        return true;
    }

    public void EndBicycleRide()
    {
        if (!IsRidingBicycle) return;
        yaw = transform.eulerAngles.y;
        IsRidingBicycle = false;
        riddenBicycle = null;
        characterController.height = standingHeight;
        characterController.center = Vector3.up * (standingHeight * 0.5f);
        targetHeight = standingHeight;
        currentStance = Stance.Standing;
        verticalVelocity = -1.5f;
        if (visualRoot != null)
        {
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;
        }
        if (cameraPivot != null)
        {
            Vector3 pivot = cameraPivot.localPosition;
            pivot.y = 1.55f;
            cameraPivot.localPosition = pivot;
        }
    }

    public void MoveWhileCycling(Vector3 velocity, float dt)
    {
        if (!IsRidingBicycle || characterController == null || !characterController.enabled) return;
        if (characterController.isGrounded && verticalVelocity < 0f) verticalVelocity = -1.5f;
        verticalVelocity += gravity * dt;
        characterController.Move((velocity + Vector3.up * verticalVelocity) * dt);
    }

    private void AnimateBicycleRiding(float bicycleSpeed)
    {
        float cadence = Time.time * (6f + bicycleSpeed * 1.3f);
        float blend = 1f - Mathf.Exp(-14f * Time.deltaTime);
        float pedal = bicycleSpeed > 0.25f ? Mathf.Sin(cadence) * 38f : 0f;
        BlendLimb(leftLeg, leftLegRest * Quaternion.Euler(-pedal, 0f, 8f), blend);
        BlendLimb(rightLeg, rightLegRest * Quaternion.Euler(pedal, 0f, -8f), blend);
        BlendLimb(leftArm, leftArmRest * Quaternion.Euler(-36f, 0f, -9f), blend);
        BlendLimb(rightArm, rightArmRest * Quaternion.Euler(-36f, 0f, 9f), blend);
    }

    public bool BeginMotorcycleRide(Vector3 seatPosition, Quaternion seatRotation)
    {
        if (IsDead || IsRidingBicycle || IsRidingMotorcycle || IsDrivingVehicle) return false;
        IsRidingMotorcycle = true;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        currentStance = Stance.Standing;
        targetHeight = standingHeight;
        if (characterController != null)
        {
            characterController.height = 1.35f;
            characterController.center = new Vector3(0f, 0.68f, 0f);
        }
        if (visualRoot != null)
        {
            visualRoot.localPosition = new Vector3(0f, 0.34f, -0.06f);
            visualRoot.localRotation = Quaternion.Euler(-8f, 180f, 0f);
            visualRoot.localScale = Vector3.one;
        }
        if (heldKnife != null) heldKnife.gameObject.SetActive(false);
        if (cameraPivot != null)
        {
            Vector3 pivot = cameraPivot.localPosition;
            pivot.y = 1.9f;
            cameraPivot.localPosition = pivot;
        }
        transform.SetPositionAndRotation(seatPosition, seatRotation);
        return true;
    }

    public void EndMotorcycleRide(Vector3 exitPosition, Quaternion exitRotation)
    {
        if (!IsRidingMotorcycle) return;
        transform.SetPositionAndRotation(exitPosition, exitRotation);
        IsRidingMotorcycle = false;
        yaw = transform.eulerAngles.y;
        if (characterController != null)
        {
            characterController.height = standingHeight;
            characterController.center = Vector3.up * (standingHeight * 0.5f);
        }
        targetHeight = standingHeight;
        currentStance = Stance.Standing;
        verticalVelocity = -1.5f;
        if (visualRoot != null)
        {
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;
            visualRoot.localScale = Vector3.one;
        }
        if (heldKnife != null) heldKnife.gameObject.SetActive(knifeDrawn);
        if (sheathedKnife != null) sheathedKnife.gameObject.SetActive(!knifeDrawn);
        if (cameraPivot != null)
        {
            Vector3 pivot = cameraPivot.localPosition;
            pivot.y = 1.55f;
            cameraPivot.localPosition = pivot;

            cameraPivot.localRotation =
        Quaternion.Euler(pitch, 0f, 0f);
        }

    }

    public void MoveWhileRidingMotorcycle(Vector3 velocity, float dt)
    {
        if (!IsRidingMotorcycle || characterController == null || !characterController.enabled) return;
        verticalVelocity = 0f;
        characterController.Move(velocity * dt);
    }

    private void AnimateMotorcycleRiding()
    {
        float blend = 1f - Mathf.Exp(-14f * Time.deltaTime);
        BlendLimb(leftArm, leftArmRest * Quaternion.Euler(-47f, 0f, -8f), blend);
        BlendLimb(rightArm, rightArmRest * Quaternion.Euler(-47f, 0f, 8f), blend);
        BlendLimb(leftLeg, leftLegRest * Quaternion.Euler(-12f, 0f, 7f), blend);
        BlendLimb(rightLeg, rightLegRest * Quaternion.Euler(-12f, 0f, -7f), blend);
    }

    public bool BeginCarRide(CarRideController car, Vector3 driverSeatPosition)
    {
        if (car == null || IsDead || IsRidingBicycle || IsRidingMotorcycle || IsDrivingVehicle) return false;
        IsDrivingVehicle = true;
        IsSprinting = false;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        visualWasActiveBeforeDriving = visualRoot != null && visualRoot.gameObject.activeSelf;
        if (visualRoot != null) visualRoot.gameObject.SetActive(false);
        if (characterController != null) characterController.enabled = false;

        if (playerCamera != null)
        {
            savedCameraLocalPosition = playerCamera.transform.localPosition;
            savedCameraLocalRotation = playerCamera.transform.localRotation;
        }
        transform.SetPositionAndRotation(driverSeatPosition, car.transform.rotation);
        return true;
    }

    public void EndCarRide(Vector3 exitPosition, Quaternion exitRotation)
    {
        if (!IsDrivingVehicle) return;
        transform.SetPositionAndRotation(exitPosition, exitRotation);
        IsDrivingVehicle = false;
        yaw = transform.eulerAngles.y;
        if (visualRoot != null) visualRoot.gameObject.SetActive(visualWasActiveBeforeDriving);
        if (characterController != null) characterController.enabled = true;
        if (playerCamera != null)
        {
            playerCamera.transform.localPosition = savedCameraLocalPosition;
            playerCamera.transform.localRotation = savedCameraLocalRotation;
        }
        verticalVelocity = -1.5f;
    }

    private void BuildKnife()
    {
        if (visualRoot == null || rightArm == null) return;
        knifeSteel = CreateKnifeMaterial(new Color(0.68f, 0.73f, 0.76f), 0.72f);
        knifeHandle = CreateKnifeMaterial(new Color(0.18f, 0.075f, 0.035f), 0.05f);
        knifeLeather = CreateKnifeMaterial(new Color(0.12f, 0.065f, 0.035f), 0f);

        knifeSheath = new GameObject("Waist Knife Sheath").transform;
        knifeSheath.SetParent(visualRoot, false);
        knifeSheath.localPosition = new Vector3(0.32f, 0.82f, -0.04f);
        knifeSheath.localRotation = Quaternion.Euler(0f, 0f, -22f);
        CreateKnifePart("Leather Scabbard", PrimitiveType.Cube, knifeSheath,
            new Vector3(0f, -0.015f, 0f), new Vector3(0.14f, 0.38f, 0.11f), knifeLeather);
        CreateKnifePart("Scabbard Belt Loop", PrimitiveType.Cube, knifeSheath,
            new Vector3(0f, 0.12f, -0.055f), new Vector3(0.19f, 0.07f, 0.035f), knifeHandle);

        sheathedKnife = CreateKnifeModel("Sheathed Knife", knifeSheath);
        sheathedKnife.localPosition = new Vector3(0f, 0.015f, 0.062f);
        sheathedKnife.localRotation = Quaternion.identity;
        heldKnife = CreateKnifeModel("Held Knife", visualRoot);
        heldKnife.gameObject.SetActive(false);
    }

    private Material CreateKnifeMaterial(Color color, float metallic)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        return material;
    }

    private Transform CreateKnifeModel(string objectName, Transform parent)
    {
        Transform root = new GameObject(objectName).transform;
        root.SetParent(parent, false);
        CreateKnifePart("Knife Grip", PrimitiveType.Cylinder, root,
            new Vector3(0f, -0.085f, 0f), new Vector3(0.045f, 0.095f, 0.045f), knifeHandle);
        CreateKnifePart("Cross Guard", PrimitiveType.Cube, root,
            new Vector3(0f, 0.015f, 0f), new Vector3(0.13f, 0.035f, 0.055f), knifeSteel);
        CreateKnifePart("Grip Pommel", PrimitiveType.Cylinder, root,
            new Vector3(0f, -0.18f, 0f), new Vector3(0.035f, 0.015f, 0.035f), knifeSteel);
        CreateKnifePart("Grip Wrap", PrimitiveType.Cube, root,
            new Vector3(0f, -0.085f, 0.024f), new Vector3(0.035f, 0.13f, 0.012f), knifeLeather);
        CreateKnifeBlade(root);
        return root;
    }

    private void CreateKnifeBlade(Transform parent)
    {
        GameObject blade = new GameObject("Tapered Steel Blade");
        blade.transform.SetParent(parent, false);
        Mesh mesh = new Mesh { name = "Low Poly Knife Blade" };
        mesh.vertices = new[]
        {
            new Vector3(-0.044f, 0.025f, -0.012f), new Vector3(0.044f, 0.025f, -0.012f),
            new Vector3(-0.029f, 0.31f, -0.008f), new Vector3(0.029f, 0.31f, -0.008f),
            new Vector3(0f, 0.45f, 0f),
            new Vector3(-0.044f, 0.025f, 0.012f), new Vector3(0.044f, 0.025f, 0.012f),
            new Vector3(-0.029f, 0.31f, 0.008f), new Vector3(0.029f, 0.31f, 0.008f)
        };
        mesh.triangles = new[]
        {
            0,2,3, 0,3,1, 2,4,3, 5,6,7, 6,8,7, 7,8,4,
            0,5,2, 5,7,2, 1,3,6, 6,3,8, 2,7,4, 3,4,8,
            0,1,5, 1,6,5
        };
        mesh.RecalculateNormals();
        blade.AddComponent<MeshFilter>().sharedMesh = mesh;
        blade.AddComponent<MeshRenderer>().sharedMaterial = knifeSteel;
    }

    private static Transform CreateKnifePart(string partName, PrimitiveType shape, Transform parent,
                                              Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        return part.transform;
    }

    private void UpdateKnife()
    {
        if (heldKnife == null || IsDead) return;
        float dt = Time.deltaTime;
        knifeAttackCooldown = Mathf.Max(0f, knifeAttackCooldown - dt);
        if (Input.GetKeyDown(KeyCode.Alpha1) && !knifeTransitioning && knifeAttackTime <= 0f)
        {
            knifeTransitioning = true;
            knifeTransitionDraw = !knifeDrawn;
            knifeTransitionTime = 0f;
            if (knifeTransitionDraw)
            {
                heldKnife.SetParent(visualRoot, false);
                heldKnife.SetPositionAndRotation(knifeSheath.TransformPoint(new Vector3(0f, 0.015f, 0.062f)),
                                                 knifeSheath.rotation);
                heldKnife.gameObject.SetActive(true);
            }
            else heldKnife.SetParent(visualRoot, true);
        }
        if (Input.GetMouseButtonDown(0) && knifeDrawn && !knifeTransitioning &&
            knifeAttackTime <= 0f && knifeAttackCooldown <= 0f)
        {
            knifeAttackTime = KnifeAttackDuration;
            knifeAttackCooldown = KnifeAttackCooldown;
            knifeHitApplied = false;
        }

        if (knifeTransitioning)
        {
            knifeTransitionTime += dt;
            float t = Mathf.Clamp01(knifeTransitionTime / KnifeTransitionDuration);
            float eased = t * t * (3f - 2f * t);
            Vector3 hipPosition = knifeSheath.TransformPoint(new Vector3(0f, 0.015f, 0.062f));
            Quaternion hipRotation = knifeSheath.rotation;
            Vector3 handPosition = rightArm.TransformPoint(new Vector3(0.18f, -1.05f, 0.30f));
            Quaternion handRotation = rightArm.rotation * KnifeHandLocalRotation;
            float move = knifeTransitionDraw ? eased : 1f - eased;
            heldKnife.SetPositionAndRotation(Vector3.Lerp(hipPosition, handPosition, move),
                                             Quaternion.Slerp(hipRotation, handRotation, move));
            float armLift = Mathf.Sin(t * Mathf.PI) * 42f;
            rightArm.localRotation = rightArmRest * Quaternion.Euler(-armLift, 0f, 0f);
            if (t >= 1f)
            {
                knifeTransitioning = false;
                knifeDrawn = knifeTransitionDraw;
                if (knifeDrawn) AttachKnifeToHand();
                else heldKnife.SetParent(visualRoot, true);
                heldKnife.gameObject.SetActive(knifeDrawn);
                if (sheathedKnife != null) sheathedKnife.gameObject.SetActive(!knifeDrawn);
            }
            return;
        }

        if (knifeAttackTime > 0f)
        {
            knifeAttackTime = Mathf.Max(0f, knifeAttackTime - dt);
            float t = 1f - knifeAttackTime / KnifeAttackDuration;
            float pitch = t < 0.32f ? Mathf.Lerp(-48f, -72f, t / 0.32f) :
                          t < 0.68f ? Mathf.Lerp(-72f, 52f, (t - 0.32f) / 0.36f) :
                                      Mathf.Lerp(52f, 0f, (t - 0.68f) / 0.32f);
            rightArm.localRotation = rightArmRest * Quaternion.Euler(pitch, 0f, 0f);
            if (!knifeHitApplied && t >= 0.48f)
            {
                knifeHitApplied = true;
                HitZombieWithKnife();
            }
        }
        else if (knifeDrawn)
        {
            rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation,
                rightArmRest * Quaternion.Euler(-18f, 0f, 0f), 1f - Mathf.Exp(-10f * dt));
        }
    }

    private static readonly Quaternion KnifeHandLocalRotation =
        Quaternion.FromToRotation(Vector3.up, new Vector3(0.68f, 0.12f, 0.72f).normalized);

    private void AttachKnifeToHand()
    {
        heldKnife.SetParent(rightArm, false);
        heldKnife.localPosition = new Vector3(0.18f, -1.05f, 0.30f);
        heldKnife.localRotation = KnifeHandLocalRotation;
        Vector3 scale = rightArm.localScale;
        heldKnife.localScale = new Vector3(1f / Mathf.Max(0.001f, scale.x),
                                           1f / Mathf.Max(0.001f, scale.y),
                                           1f / Mathf.Max(0.001f, scale.z));
    }

    private void HitZombieWithKnife()
    {
        Vector3 center = transform.position + transform.forward * 0.82f + Vector3.up * 0.92f;
        Collider[] hits = Physics.OverlapSphere(center, 1.12f, Physics.DefaultRaycastLayers,
                                                QueryTriggerInteraction.Collide);
        ZombieChaser closest = null;
        float closestDistance = float.MaxValue;
        for (int i = 0; i < hits.Length; i++)
        {
            ZombieChaser zombie = hits[i].GetComponentInParent<ZombieChaser>();
            if (zombie == null) continue;
            Vector3 toZombie = zombie.transform.position - transform.position;
            toZombie.y = 0f;
            if (toZombie.sqrMagnitude > 0.01f && Vector3.Dot(transform.forward, toZombie.normalized) < -0.15f) continue;
            float distance = toZombie.sqrMagnitude;
            if (distance < closestDistance) { closest = zombie; closestDistance = distance; }
        }
        if (closest != null) closest.TakeDamage(KnifeDamage);
    }

    private void OnDestroy()
    {
        DestroyKnifeMeshes(heldKnife);
        DestroyKnifeMeshes(sheathedKnife);
        if (knifeSteel != null) Destroy(knifeSteel);
        if (knifeHandle != null) Destroy(knifeHandle);
        if (knifeLeather != null) Destroy(knifeLeather);
    }

    private static void DestroyKnifeMeshes(Transform knifeRoot)
    {
        if (knifeRoot == null) return;
        MeshFilter[] filters = knifeRoot.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
            if (filters[i].sharedMesh != null) Destroy(filters[i].sharedMesh);
    }

    private void ReadLook()
    {
        if (cursorReleased || cameraPivot == null) return;
        yaw += Input.GetAxisRaw("Mouse X") * mouseSensitivity;
        pitch -= Input.GetAxisRaw("Mouse Y") * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, minimumPitch, maximumPitch);
        if (!IsRidingBicycle && !IsRidingMotorcycle && !IsDrivingVehicle)
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (IsRidingMotorcycle)
        {
            // ปรับกล้องให้หันตามทิศทางมอเตอร์ไซค์
            cameraPivot.localRotation =
                Quaternion.Euler(pitch, 180f, 0f);
        }
        else
        {
            cameraPivot.localRotation =
                Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    private void HandleCameraZoom()
    {
        if (playerCamera == null || cameraPivot == null || cursorReleased || IsDead) return;
        float scroll = Input.GetAxisRaw("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.001f)
        {
            targetCameraDistance = Mathf.Clamp(targetCameraDistance - scroll * zoomSensitivity, minimumCameraDistance, maximumCameraDistance);
        }

        Vector3 localPosition = playerCamera.transform.localPosition;
        localPosition.z = Mathf.Lerp(localPosition.z, -targetCameraDistance,
            1f - Mathf.Exp(-zoomSharpness * Time.deltaTime));
        playerCamera.transform.localPosition = localPosition;
    }

    private bool UpdateForwardRoll()
    {
        if (IsDead || characterController == null || !characterController.enabled)
        {
            rollElapsed = -1f;
            return false;
        }
        bool sprintKey = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (rollElapsed < 0f)
        {
            Vector2 move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (!sprintKey || move.sqrMagnitude <= 0.04f || currentStamina <= 0f ||
                !characterController.isGrounded || !Input.GetKeyDown(KeyCode.C)) return false;
            rollElapsed = 0f;
            rollDirection = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (rollDirection.sqrMagnitude < 0.1f) rollDirection = Vector3.forward;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            rollElapsed = -1f;
            if (characterController.isGrounded)
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            return false;
        }

        float dt = Time.deltaTime;
        rollElapsed += dt;
        float t = Mathf.Clamp01(rollElapsed / Mathf.Max(0.2f, rollDuration));
        IsSprinting = false;
        currentStamina = Mathf.Max(0f, currentStamina - sprintDrainPerSecond * dt);
        staminaRecoveryTimer = staminaRecoveryDelay;
        currentStance = Stance.Crouching;
        targetHeight = crouchingHeight;
        float height = Mathf.MoveTowards(characterController.height, crouchingHeight, stanceSharpness * dt);
        characterController.height = height;
        characterController.center = Vector3.up * (height * 0.5f);
        if (characterController.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * dt;
        horizontalVelocity = rollDirection * rollSpeed;
        characterController.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
        transform.rotation = Quaternion.LookRotation(rollDirection, Vector3.up);
        yaw = transform.eulerAngles.y;
        if (cameraPivot != null)
        {
            Vector3 p = cameraPivot.localPosition;
            p.y = Mathf.Lerp(p.y, 1.1f, 1f - Mathf.Exp(-stanceSharpness * dt));
            cameraPivot.localPosition = p;
        }
        float tuck = Mathf.Sin(t * Mathf.PI);
        if (visualRoot != null)
        {
            Quaternion rotation = Quaternion.Euler(360f * Mathf.SmoothStep(0f, 1f, t), 0f, 0f);
            Vector3 center = Vector3.up * 0.78f;
            visualRoot.localRotation = rotation;
            visualRoot.localPosition = center - rotation * center;
            visualRoot.localScale = Vector3.one;
        }
        float blend = 1f - Mathf.Exp(-18f * dt);
        BlendLimb(leftArm, leftArmRest * Quaternion.Euler(55f * tuck, 0f, 0f), blend);
        BlendLimb(rightArm, rightArmRest * Quaternion.Euler(55f * tuck, 0f, 0f), blend);
        BlendLimb(leftLeg, leftLegRest * Quaternion.Euler(-65f * tuck, 0f, 0f), blend);
        BlendLimb(rightLeg, rightLegRest * Quaternion.Euler(-65f * tuck, 0f, 0f), blend);
        if (t >= 1f) rollElapsed = -1f;
        return true;
    }

    private void ReadMovement()
    {
        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        input = Vector2.ClampMagnitude(input, 1f);
        if (IsDead) input = Vector2.zero;

        bool wantsCrawl = Input.GetKey(KeyCode.C) &&
            !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift);
        bool wantsCrouch = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        currentStance = wantsCrawl ? Stance.Crawling : wantsCrouch ? Stance.Crouching : Stance.Standing;
        targetHeight = currentStance == Stance.Crawling ? crawlingHeight :
                       currentStance == Stance.Crouching ? crouchingHeight : standingHeight;

        bool wantsRun = !IsDead && currentStance == Stance.Standing && input.sqrMagnitude > 0.04f &&
                        (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        if (wantsRun && currentStamina > 0f)
        {
            IsSprinting = true;
            currentStamina = Mathf.Max(0f, currentStamina - sprintDrainPerSecond * Time.deltaTime);
            staminaRecoveryTimer = staminaRecoveryDelay;
        }
        else
        {
            IsSprinting = false;
            staminaRecoveryTimer = Mathf.Max(0f, staminaRecoveryTimer - Time.deltaTime);
            if (staminaRecoveryTimer <= 0f)
                currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRecoveryPerSecond * Time.deltaTime);
        }
        bool running = wantsRun && currentStamina > 0f;
        float speed = currentStance == Stance.Crawling ? crawlSpeed :
                      currentStance == Stance.Crouching ? crouchSpeed :
                      running ? runSpeed : walkSpeed;

        Vector3 wishDirection = transform.right * input.x + transform.forward * input.y;
        Vector3 targetVelocity = wishDirection * speed;
        horizontalVelocity = Vector3.Lerp(horizontalVelocity, targetVelocity, 1f - Mathf.Exp(-movementSharpness * Time.deltaTime));

        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        if (!IsDead && currentStance == Stance.Standing && characterController.isGrounded && Input.GetKeyDown(KeyCode.Space))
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
        if (IsDead)
        {
            cursorReleased = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }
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

    public void SetInventoryCursor(bool visible)
    {
        if (visible)
        {
            cursorReleased = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (!IsDead) LockCursor();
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

