
using Unity.Netcode;
using UnityEngine;
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]

[RequireComponent(typeof(Player))]
public class Player1Controller : NetworkBehaviour
{
    public Animator anim;

    [Header("Configuración de Velocidad")]
    private const float moveSpeed = 45;

    private Rigidbody2D rb;
    private Vector2 movementInput;
    private Player player;

    private ZoneGameControls controls;

    public float movementSpeedMultiplier = 1f;

    [SerializeField] private float footstepInterval = 0.5f;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.05f;

    private float footstepTimer;

    private void Awake()
    {
        controls = new ZoneGameControls();
        traceBody = GetComponent<Rigidbody2D>();
        tracePlayer = GetComponent<Player>();
        traceNearby = GetComponent<PlayerNearbyObjects>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
            controls.Gameplay.Enable();
    }

    public override void OnNetworkDespawn()
    {
        if (traceActive)
            TraceFinish("despawn");

        UnsubscribeFromInventory();
        controls.Gameplay.Disable();
    }

    public override void OnDestroy()
    {
        UnsubscribeFromInventory();
        controls?.Dispose();
        base.OnDestroy();
    }

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        player = GetComponent<Player>();

        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        UpdateMovementSpeed();

        player.inventory.OnInventoryChanged += UpdateMovementSpeed;
    }

    private void UnsubscribeFromInventory()
    {
        if (player != null)
            player.inventory.OnInventoryChanged -= UpdateMovementSpeed;
    }

    private void UpdateMovementSpeed()
    {
        bool hasAgilityPotion = player.inventory.TryToGet(
            ItemType.AgilityPotion
        ) != ItemType.None;

        int bonus = hasAgilityPotion
            ? ItemVault.GetBuffValue(ItemType.AgilityPotion, BuffApplierType.Movement)
            : 0;

        movementSpeedMultiplier = 1f + bonus / 100f;
    }

    private void Update()
    {
        TraceRecord("update.enter");
        if (traceActive && IsOwner)
            traceUpdates++;

        if (!IsOwner)
        {
            TraceRecord("update.exit");
            return;
        }

        if (player.LocalState != PlayerState.Normal)
        {
            movementInput = Vector2.zero;
            player.IsWalking.Value = false;
            TraceRecord("update.exit");
            TraceFinishIfReady();
            return;
        }

        movementInput = controls.Gameplay.Move.ReadValue<Vector2>();
        movementInput = movementInput.normalized;

        player.IsWalking.Value = movementInput != Vector2.zero;

        if (movementInput != Vector2.zero)
            UpdateDirection();

        //UpdateFootsteps();
        TraceRecord("update.exit");
        TraceFinishIfReady();
    }

    private void UpdateFootsteps()
    {
        if (!IsOwner)
            return;

        if (movementInput == Vector2.zero)
        {
            footstepTimer = 0f;
            return;
        }

        footstepTimer += Time.deltaTime;

        if (footstepTimer >= footstepInterval)
        {
            footstepTimer = 0f;

            AudioManager.Instance.PlaySFXSound(
                GameSounds.GetSFXSound(SFXType.Footstep),
                footstepVolume
            );
        }
    }

    private void FixedUpdate()
    {
        traceFixedIndex++;
        TraceRecord("fixed.enter");
        if (traceActive && IsOwner)
            traceFixedUpdates++;

        if (!IsOwner)
        {
            TraceRecord("fixed.exit");
            return;
        }

        if (player.LocalState != PlayerState.Normal)
        {
            movementInput = Vector2.zero;
            rb.linearVelocity = Vector2.zero;
            TraceRecord("fixed.exit.zero");
            return;
        }

        rb.linearVelocity = movementInput * (moveSpeed * movementSpeedMultiplier);
        TraceRecord("fixed.exit.velocity");
    }

    // Temporary diagnostics. Keep a short history before each teleport.
    private const int TraceHistorySize = 64;
    private const int TraceCaptureSize = 768;
    private static long traceSequence;
    private TraceSample[] traceHistory;
    private TraceSample[] traceCapture;
    private int traceHistoryNext, traceHistoryCount, traceCount, traceDropped;
    private int traceUpdates, traceFixedUpdates, traceFixedIndex;
    private bool traceActive;
    private Rigidbody2D traceBody;
    private Player tracePlayer;
    private PlayerNearbyObjects traceNearby;

    private struct TraceSample
    {
        public long sequence;
        public int frame, fixedIndex, otherId, contactCount;
        public float time, fixedTime, separation, normalImpulse;
        public bool inFixed, server, host, owner;
        public ulong objectId, ownerId, localId;
        public string phase, detail, otherName, otherObject, otherTag;
        public int otherLayer, chest, border, river, grandma, crossroads, trade, cursed;
        public Vector3 transformPosition;
        public Vector2 bodyPosition, velocity, input, point, normal;
        public RigidbodyType2D bodyType;
        public PlayerState state;
        public bool hasContact;
    }

    private static int TraceId(UnityEngine.Object obj)
    {
        return obj != null ? obj.GetInstanceID() : 0;
    }

    private bool TraceEligible => IsSpawned && IsOwner && traceBody != null;

    public static void TraceFor(Player target, string phase, string detail = null)
    {
        if (target == null || !target.IsSpawned || !target.IsOwner)
            return;

        if (target.TryGetComponent<Player1Controller>(out var controller))
            controller.TraceRecord(phase, detail);
    }

    public void TraceBegin(string destination)
    {
        if (!TraceEligible)
            return;

        if (traceActive)
        {
            TraceRecord("teleport.overlap", destination);
            traceUpdates = 0;
            traceFixedUpdates = 0;
            return;
        }

        if (traceCapture == null)
            traceCapture = new TraceSample[TraceCaptureSize];

        traceCount = 0;
        traceDropped = 0;
        for (int i = 0; i < traceHistoryCount; i++)
        {
            int index = (traceHistoryNext - traceHistoryCount + i + TraceHistorySize)
                % TraceHistorySize;
            traceCapture[traceCount++] = traceHistory[index];
        }

        traceActive = true;
        traceUpdates = 0;
        traceFixedUpdates = 0;
        TraceRecord("teleport.before", destination);
    }

    public void TraceRecord(
        string phase,
        string detail = null,
        Collider2D other = null,
        ContactPoint2D? contact = null,
        int contactCount = 0)
    {
        if (!TraceEligible)
            return;

        TraceSample sample = new TraceSample
        {
            sequence = ++traceSequence,
            frame = Time.frameCount,
            time = Time.time,
            fixedTime = Time.fixedTime,
            inFixed = Time.inFixedTimeStep,
            fixedIndex = traceFixedIndex,
            server = IsServer,
            host = IsHost,
            owner = IsOwner,
            objectId = NetworkObjectId,
            ownerId = OwnerClientId,
            localId = NetworkManager.LocalClientId,
            phase = phase,
            detail = detail,
            transformPosition = transform.position,
            bodyPosition = traceBody.position,
            velocity = traceBody.linearVelocity,
            bodyType = traceBody.bodyType,
            input = movementInput,
            state = tracePlayer.LocalState,
            chest = TraceId(traceNearby != null ? traceNearby.NearbyChest : null),
            border = TraceId(traceNearby != null ? traceNearby.CurrentBorderZone : null),
            river = TraceId(traceNearby != null ? traceNearby.CurrentRiverInteraction : null),
            grandma = TraceId(traceNearby != null ? traceNearby.NearbyGrandma : null),
            crossroads = TraceId(traceNearby != null ? traceNearby.ForgottenCrossroads : null),
            trade = TraceId(traceNearby != null ? traceNearby.tradeCollider : null),
            cursed = TraceId(traceNearby != null ? traceNearby.cursedArea : null),
            contactCount = contactCount
        };

        if (other != null)
        {
            sample.otherId = other.GetInstanceID();
            sample.otherName = other.name;
            sample.otherObject = other.gameObject.name;
            sample.otherTag = other.tag;
            sample.otherLayer = other.gameObject.layer;
        }

        if (contact.HasValue)
        {
            ContactPoint2D point = contact.Value;
            sample.hasContact = true;
            sample.point = point.point;
            sample.normal = point.normal;
            sample.separation = point.separation;
            sample.normalImpulse = point.normalImpulse;
        }

        if (traceActive)
        {
            if (traceCount < TraceCaptureSize)
                traceCapture[traceCount++] = sample;
            else
                traceDropped++;
        }
        else
        {
            if (traceHistory == null)
                traceHistory = new TraceSample[TraceHistorySize];

            traceHistory[traceHistoryNext] = sample;
            traceHistoryNext = (traceHistoryNext + 1) % TraceHistorySize;
            traceHistoryCount = Mathf.Min(traceHistoryCount + 1, TraceHistorySize);
        }
    }

    private void TraceCollision(string phase, Collision2D collision)
    {
        if (!TraceEligible)
            return;

        int count = collision.contactCount;
        if (count == 0)
        {
            TraceRecord(phase, other: collision.collider);
            return;
        }

        for (int i = 0; i < count; i++)
            TraceRecord(phase, other: collision.collider,
                contact: collision.GetContact(i), contactCount: count);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TraceCollision("collision.enter", collision);
        TraceCollisionGeometry(collision);
    }

    private static string TraceHierarchy(Transform current)
    {
        var names = new System.Collections.Generic.Stack<string>();
        while (current != null)
        {
            names.Push(current.name);
            current = current.parent;
        }

        return "/" + string.Join("/", names);
    }

    private static void TraceColliderGeometry(
        System.Text.StringBuilder log, string label, Collider2D collider)
    {
        if (collider == null)
        {
            log.AppendLine(label + "=null");
            return;
        }

        GameObject obj = collider.gameObject;
        Transform pose = collider.transform;
        Bounds bounds = collider.bounds;
        Rigidbody2D attachedBody = collider.attachedRigidbody;

        log.AppendLine(label + " name=" + collider.name +
            " type=" + collider.GetType().Name +
            " gameObject=" + obj.name +
            " gameObjectId=" + obj.GetInstanceID() +
            " colliderId=" + collider.GetInstanceID());
        log.AppendLine("  scene=" + obj.scene.name + " scenePath=" + obj.scene.path +
            " hierarchy=" + TraceHierarchy(pose));
        log.AppendLine($"  position={pose.position.ToString("F4")} " +
            $"lossyScale={pose.lossyScale.ToString("F4")} " +
            $"rotation={pose.rotation.ToString("F4")} " +
            $"euler={pose.eulerAngles.ToString("F4")}");
        log.AppendLine($"  bounds.center={bounds.center.ToString("F4")} " +
            $"size={bounds.size.ToString("F4")} " +
            $"min={bounds.min.ToString("F4")} max={bounds.max.ToString("F4")}");
        log.AppendLine($"  enabled={collider.enabled} activeInHierarchy={obj.activeInHierarchy} " +
            $"isTrigger={collider.isTrigger} layer={obj.layer} " +
            $"layerName={LayerMask.LayerToName(obj.layer)}");

        if (attachedBody != null)
        {
            log.AppendLine($"  attachedRigidbodyId={attachedBody.GetInstanceID()} " +
                $"position={attachedBody.position.ToString("F4")} " +
                $"rotation={attachedBody.rotation:F4}");
        }
        else
        {
            log.AppendLine("  attachedRigidbody=null");
        }

        if (collider is CapsuleCollider2D capsule)
        {
            log.AppendLine($"  capsule.size={capsule.size.ToString("F4")} " +
                $"direction={capsule.direction} offset={capsule.offset.ToString("F4")} " +
                $"transformOffset={pose.TransformPoint(capsule.offset).ToString("F4")}");
        }
    }

    private void TraceCollisionGeometry(Collision2D collision)
    {
        // Resolve both sides using the player's body, including compound colliders.
        Collider2D other = collision.collider;
        Collider2D own = collision.otherCollider;
        if (other != null && other.attachedRigidbody == traceBody)
        {
            Collider2D swap = own;
            own = other;
            other = swap;
        }

        var log = new System.Text.StringBuilder();
        log.AppendLine($"[TeleportCollider] frame={Time.frameCount} " +
            $"time={Time.time:F5} fixedTime={Time.fixedTime:F5} " +
            $"inFixed={Time.inFixedTimeStep} spawned={IsSpawned} " +
            $"owner={IsOwner} server={IsServer} " +
            $"networkObjectId={(IsSpawned ? NetworkObjectId : 0)} " +
            $"contacts={collision.contactCount}");
        TraceColliderGeometry(log, "other", other);
        TraceColliderGeometry(log, "player", own);

        if (other != null)
        {
            for (Transform parent = other.transform.parent; parent != null; parent = parent.parent)
            {
                log.AppendLine($"  parent={parent.name} id={parent.gameObject.GetInstanceID()} " +
                    $"position={parent.position.ToString("F4")} " +
                    $"localPosition={parent.localPosition.ToString("F4")} " +
                    $"lossyScale={parent.lossyScale.ToString("F4")} " +
                    $"rotation={parent.rotation.ToString("F4")}");
            }
        }

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint2D contact = collision.GetContact(i);
            log.AppendLine($"  contact[{i}] point={contact.point.ToString("F4")} " +
                $"normal={contact.normal.ToString("F4")} separation={contact.separation:F5}");
        }

        Debug.Log(log.ToString(), this);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TraceCollision("collision.stay", collision);
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        TraceCollision("collision.exit", collision);
    }

    private void TraceFinishIfReady()
    {
        if (traceActive && traceUpdates >= 3 && traceFixedUpdates >= 3)
            TraceFinish("complete");
    }

    private void TraceFinish(string reason)
    {
        TraceRecord("trace.end", reason);
        traceActive = false;
        traceHistoryCount = 0;
        traceHistoryNext = 0;

        // Emit bounded chunks after capture, keeping the sequence numbers.
        const int rowsPerMessage = 32;
        var buffer = new System.Text.StringBuilder();
        for (int i = 0; i < traceCount; i++)
        {
            if (i % rowsPerMessage == 0)
            {
                buffer.Clear();
                buffer.AppendLine($"[TeleportTrace] reason={reason} dropped={traceDropped} " +
                    $"rows={i}/{traceCount}");
            }

            TraceSample s = traceCapture[i];
            buffer.AppendLine(
                $"seq={s.sequence} phase={s.phase} detail={s.detail} " +
                $"frame={s.frame} time={s.time:F5} fixedTime={s.fixedTime:F5} " +
                $"inFixed={s.inFixed} fixedIndex={s.fixedIndex} " +
                $"server={s.server} host={s.host} owner={s.owner} " +
                $"object={s.objectId} ownerId={s.ownerId} localId={s.localId} " +
                $"state={s.state} body={s.bodyType} " +
                $"T={s.transformPosition.ToString("F4")} RB={s.bodyPosition.ToString("F4")} " +
                $"V={s.velocity.ToString("F4")} input={s.input.ToString("F4")} " +
                $"other={s.otherName} go={s.otherObject} id={s.otherId} " +
                $"tag={s.otherTag} layer={s.otherLayer} contacts={s.contactCount}" +
                (s.hasContact ? $" point={s.point.ToString("F4")} normal={s.normal.ToString("F4")}" +
                    $" separation={s.separation:F5} impulse={s.normalImpulse:F5}" : "") +
                $" nearby[chest={s.chest} border={s.border} river={s.river}" +
                $" grandma={s.grandma} crossroads={s.crossroads} trade={s.trade} cursed={s.cursed}]");

            if ((i + 1) % rowsPerMessage == 0 || i + 1 == traceCount)
                Debug.Log(buffer.ToString(), this);
        }
    }

    private void UpdateDirection()
    {
        if (Mathf.Abs(movementInput.x) > Mathf.Abs(movementInput.y))
        {
            player.NetworkDirection.Value =
                movementInput.x > 0 ? 2 : 3;

            return;
        }

        player.NetworkDirection.Value =
            movementInput.y > 0 ? 1 : 0;
    }
}
