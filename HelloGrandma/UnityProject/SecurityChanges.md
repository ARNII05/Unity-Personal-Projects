# SecurityChanges — auditoría explicativa de la primera fase

> Documento basado en el código actual y en la versión `HEAD` recuperada con Git. Los fragmentos **ANTES** provienen del historial (`git show HEAD:...`) y los **DESPUÉS** del árbol de trabajo. Se incluyen métodos y bloques afectados directamente, no archivos enteros. Crear este documento no modifica código del juego.

## Alcance

Archivos de juego modificados en esta fase:

- `Assets/MyProject/Scripts/ZoneGame/Player/Player.cs`
- `Assets/MyProject/Scripts/ZoneGame/Core/MapManager.cs`
- `Assets/MyProject/Scripts/ZoneGame/UI/RabbitMapUI.cs`
- `Assets/MyProject/Scripts/ZoneGame/Zones/SwampNetwork.cs`

---

## 1. Estados del jugador: `SetState`, `SetNewStateRpc` y `SetStateFromServer`

### ANTES — `Player.SetState`

```csharp
public void SetState(PlayerState newState)
{
    if (!IsOwner)
        return;

    LocalState = newState;

    if (CursorManager.Instance != null)
        CursorManager.Instance.UpdateCursor(newState);

    if (InteractionTooltipUI.Instance != null)
        InteractionTooltipUI.Instance.UpdateVisibility(newState);

    SetNewStateRpc(newState);
}
```

### ANTES — `Player.SetNewStateRpc`

```csharp
[Rpc(SendTo.Server)]
public void SetNewStateRpc(PlayerState newState)
{
    State.Value = newState;
}
```

### DESPUÉS — `Player.SetState`

```csharp
public void SetState(PlayerState newState)
{
    if (!IsOwner)
        return;

    LocalState = newState;

    if (CursorManager.Instance != null)
        CursorManager.Instance.UpdateCursor(newState);

    if (InteractionTooltipUI.Instance != null)
        InteractionTooltipUI.Instance.UpdateVisibility(newState);

    // Transitioning is accepted only through the server-validated
    // zone-move request. InSwamp and Endgame are server-controlled.
    if (newState != PlayerState.Transitioning &&
        newState != PlayerState.InSwamp &&
        newState != PlayerState.Endgame)
        SetNewStateRpc(newState);
}
```

### DESPUÉS — `SetNewStateRpc`, validadores y `SetStateFromServer`

```csharp
[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
public void SetNewStateRpc(PlayerState newState, RpcParams rpcParams = default)
{
    if (rpcParams.Receive.SenderClientId != OwnerClientId ||
        !IsClientRequestedState(newState) ||
        !IsAllowedClientStateTransition(State.Value, newState))
        return;

    if (newState == PlayerState.Normal &&
        (zoneTransitionPending || rabbitTeleportPending))
    {
        returnToNormalPending = true;
        return;
    }

    State.Value = newState;
}

private bool IsClientRequestedState(PlayerState state)
{
    return state is
        PlayerState.Normal or
        PlayerState.SelectingRole or
        PlayerState.UsingBestiary or
        PlayerState.UsingMap or
        PlayerState.RabbitDialogueInteraction or
        PlayerState.RabbitMapUI or
        PlayerState.Trade or
        PlayerState.GrandmaDialogueInteraction or
        PlayerState.CaughtByWolf or
        PlayerState.Inventory or
        PlayerState.BuffsUI or
        PlayerState.ChestInventory or
        PlayerState.PauseMenu or
        PlayerState.AncientChestUI or
        PlayerState.MissingLogsUI;
}

private bool IsAllowedClientStateTransition(PlayerState current, PlayerState next)
{
    if (next == PlayerState.Normal)
        return current != PlayerState.Endgame;

    if (current == next)
        return true;

    if (current == PlayerState.Normal ||
        current == PlayerState.CaughtByWolf)
        return true;

    return (current, next) switch
    {
        (PlayerState.SelectingRole, PlayerState.PauseMenu) => true,
        (PlayerState.PauseMenu, PlayerState.SelectingRole) => true,
        _ => false
    };
}

public void SetStateFromServer(PlayerState newState)
{
    if (!IsServer)
        return;

    State.Value = newState;
}
```

### Diferencias y funcionamiento

- Antes, `SetState` siempre llamaba a `SetNewStateRpc` después de actualizar la UI local. Ahora deja fuera de esa RPC `Transitioning`, `InSwamp` y `Endgame`.
- `[Rpc(SendTo.Server)]` pasó a especificar `InvokePermission = RpcInvokePermission.Owner`: NGO restringe quién puede invocar la RPC al propietario del `NetworkObject`.
- `RpcParams` permite leer `SenderClientId`; la comparación con `OwnerClientId` comprueba explícitamente que el emisor sea el propietario de este Player.
- `IsClientRequestedState` limita la petición del cliente a los estados enumerados. `Transitioning`, `InSwamp` y `Endgame` no están en esa lista.
- `IsAllowedClientStateTransition` compara el estado actual y el solicitado. Permite conservar el mismo estado, ciertas solicitudes desde `Normal` o `CaughtByWolf`, volver a `Normal` salvo desde `Endgame`, y las dos transiciones explícitas entre `SelectingRole` y `PauseMenu`.
- Si el cliente pide `Normal` durante una transición pendiente, se difiere mediante `returnToNormalPending`.
- `SetStateFromServer` es una llamada local —no una RPC— que comprueba `IsServer` antes de escribir en `State.Value`. No contiene una lista de estados permitidos: el código que lo llama decide qué estado asignar.

### Qué problema evita y efecto en el juego

Antes, el cuerpo de `SetNewStateRpc` escribía cualquier estado recibido. Ahora una solicitud de cliente tiene que proceder del propietario y superar las comprobaciones de valor y transición. El servidor conserva una ruta distinta para imponer estados como `InSwamp`.

**Límite:** hay otros lugares del proyecto que escriben directamente `State.Value`; este cambio no los centraliza ni valida sus estados.

---

## 2. Transiciones entre zonas y actualización de `NetworkMapPos`

### ANTES — `MapManager.OnSwapingZone`

```csharp
public void OnSwapingZone(
    Player player,
    Direction direction,
    Side side)
{
    PlayerMoveResult moveResult =
        CanSwapZone(
            player.NetworkMapPos.Value,
            direction
        );

    if (!moveResult.canMove)
    {
        LogManager.Log(
            $"Cannot move {direction}. Out of bounds."
        );

        return;
    }

    Vector2Int newPos =
        moveResult.newPos;

    if (player.State.Value == PlayerState.Transitioning)
        return;

    UIManager.Instance.PlayZoneTransition(
        () =>
        {
            player.NearbyObjects.ClearNearbyObjects();

            Vector3 entryPosition =
                GetPlayerEntryPoint(
                    player,
                    direction,
                    newPos,
                    side
                );

            if (player.TryGetComponent<NetworkTransform>(out var networkTransform))
            {
                networkTransform.Teleport(
                    entryPosition,
                    player.transform.rotation,
                    player.transform.localScale
                );
            }
            else
            {
                player.transform.position = entryPosition;
            }

            player.SetNetworkMapPosServerRpc(
                newPos,
                direction
            );
        },
        player
    );
}
```

### ANTES — `Player.SetNetworkMapPosServerRpc`

```csharp
[Rpc(SendTo.Server)]
public void SetNetworkMapPosServerRpc(
    Vector2Int newPos,
    Direction direction,
    bool changeLastDirection = true)
{
    if (changeLastDirection)
        lastDirection = direction;

    NetworkMapPos.Value = newPos;
}
```

### DESPUÉS — `MapManager.OnSwapingZone`

```csharp
public void OnSwapingZone(
    Player player,
    Direction direction,
    Side side)
{
    PlayerMoveResult moveResult =
        CanSwapZone(
            player.NetworkMapPos.Value,
            direction
        );

    if (!moveResult.canMove)
    {
        LogManager.Log(
            $"Cannot move {direction}. Out of bounds."
        );

        return;
    }

    Vector2Int newPos =
        moveResult.newPos;

    if (player.State.Value == PlayerState.Transitioning)
        return;

    player.RequestZoneTransitionServerRpc(direction, newPos);

    UIManager.Instance.PlayZoneTransition(
        () =>
        {
            player.NearbyObjects.ClearNearbyObjects();

            player.SetNetworkMapPosServerRpc(newPos, direction, side);
        },
        player
    );
}
```

### DESPUÉS — inicio en `Player.RequestZoneTransitionServerRpc`

```csharp
[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
public void RequestZoneTransitionServerRpc(
    Direction direction,
    Vector2Int requestedPosition,
    RpcParams rpcParams = default)
{
    if (!IsServer ||
        rpcParams.Receive.SenderClientId != OwnerClientId ||
        State.Value != PlayerState.Normal)
        return;

    if (!TryGetAdjacentPosition(NetworkMapPos.Value, direction, out Vector2Int expectedPosition) ||
        expectedPosition != requestedPosition)
        return;

    zoneTransitionPending = true;
    returnToNormalPending = false;
    pendingZonePosition = expectedPosition;
    pendingZoneDirection = direction;
    pendingZoneTransitionDeadline = Time.time + 30f;
    State.Value = PlayerState.Transitioning;
}
```

### DESPUÉS — finalización en `Player.SetNetworkMapPosServerRpc`

```csharp
[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
public void SetNetworkMapPosServerRpc(
    Vector2Int requestedPosition,
    Direction direction,
    Side side,
    RpcParams rpcParams = default)
{
    if (!IsServer ||
        rpcParams.Receive.SenderClientId != OwnerClientId ||
        !zoneTransitionPending ||
        State.Value != PlayerState.Transitioning ||
        direction != pendingZoneDirection ||
        requestedPosition != pendingZonePosition ||
        !TryGetAdjacentPosition(NetworkMapPos.Value, direction, out Vector2Int expectedPosition) ||
        expectedPosition != requestedPosition ||
        !Enum.IsDefined(typeof(Side), side))
        return;

    zoneTransitionPending = false;
    lastDirection = direction;
    NetworkMapPos.Value = expectedPosition;
    ApplyZoneMoveVisualClientRpc(
        expectedPosition,
        direction,
        side,
        RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));

    if (returnToNormalPending)
    {
        returnToNormalPending = false;
        State.Value = PlayerState.Normal;
    }
}
```

### DESPUÉS — `Player.TryGetAdjacentPosition`

```csharp
private bool TryGetAdjacentPosition(
    Vector2Int currentPosition,
    Direction direction,
    out Vector2Int nextPosition)
{
    Vector2Int offset = direction switch
    {
        Direction.North => Vector2Int.up,
        Direction.South => Vector2Int.down,
        Direction.East => Vector2Int.right,
        Direction.West => Vector2Int.left,
        _ => Vector2Int.zero
    };

    nextPosition = currentPosition + offset;
    ZoneData[,] map = MapManager.Instance.map;

    if (offset == Vector2Int.zero ||
        currentPosition.x < 0 || currentPosition.x >= MapManager.mapWidth ||
        currentPosition.y < 0 || currentPosition.y >= MapManager.mapHeight ||
        nextPosition.x < 0 || nextPosition.x >= MapManager.mapWidth ||
        nextPosition.y < 0 || nextPosition.y >= MapManager.mapHeight ||
        map[currentPosition.y, currentPosition.x] == null ||
        map[nextPosition.y, nextPosition.x] == null ||
        map[currentPosition.y, currentPosition.x].blockedDirections.Contains(direction))
        return false;

    return true;
}
```

### DESPUÉS — RPC visual

```csharp
[Rpc(SendTo.SpecifiedInParams)]
private void ApplyZoneMoveVisualClientRpc(
    Vector2Int position,
    Direction direction,
    Side side,
    RpcParams rpcParams = default)
{
    MapManager.Instance.ApplyZoneMoveVisual(this, position, direction, side);
}
```

### Diferencias y funcionamiento

Antes, `CanSwapZone` hacía una validación previa en `MapManager`, pero la RPC de posición solo asignaba la coordenada recibida. Además, el flujo cambiaba primero el `Transform` y después la posición lógica.

Ahora:

1. `RequestZoneTransitionServerRpc` requiere propietario/remitente correctos y `State.Value == Normal`.
2. `TryGetAdjacentPosition` deriva el vecino desde la posición lógica del servidor; rechaza dirección no cardinal, límites inválidos, casillas inexistentes y bloqueo saliente en la zona actual.
3. El servidor compara el vecino con la petición y registra `pendingZonePosition`, `pendingZoneDirection` y un plazo de 30 segundos.
4. `SetNetworkMapPosServerRpc` exige el pendiente, estado `Transitioning`, coincidencia del destino/dirección, una adyacencia válida y que `Side` sea un valor definido.
5. Solo después escribe `NetworkMapPos.Value`, actualiza `lastDirection` y manda la posición visual al dueño.

En `Player.Update`, el servidor limpia los pendientes vencidos y vuelve el estado a `Normal`.

### Qué problema evita y efecto en el juego

Una coordenada arbitraria ya no basta para cambiar `NetworkMapPos`: el servidor deriva el vecino y exige que la finalización repita exactamente el destino reservado. Se conserva la animación y se usa `Side` para calcular el punto de entrada.

**Límites:** el código no demuestra que la animación haya concluido realmente; `Side` se valida como miembro del enum, no por coherencia con dirección/geometría; tampoco hay comprobación explícita de bloqueo entrante en la zona destino. `MapManager` aún inicia la animación aunque el servidor pudiera rechazar la primera solicitud; en ese caso la finalización carecería de pendiente válida.

---

## 3. Sincronización de posición visual

### ANTES — `MapManager.TeleportPlayer`

```csharp
public void TeleportPlayer(
    Player player,
    Vector2Int newPos)
{
    Vector3 tpPos = map[newPos.y, newPos.x].GetPlayerTpPosition(player == player1);

    player.transform.position = tpPos;

    player.SetNetworkMapPosServerRpc(
        newPos,
        Direction.East,
        false
    );
}
```

En `OnSwapingZone`, el código anterior calculaba el punto de entrada y hacía `NetworkTransform.Teleport` (o asignaba `transform.position`) antes de la RPC de posición. Ese bloque completo aparece en la sección 2.

### DESPUÉS — `MapManager.ApplyZoneMoveVisual`

```csharp
public void ApplyZoneMoveVisual(Player player, Vector2Int position, Direction direction, Side side)
{
    if (player == null ||
        position.x < 0 || position.x >= mapWidth ||
        position.y < 0 || position.y >= mapHeight ||
        map[position.y, position.x] == null)
        return;

    Vector3 target = GetPlayerEntryPoint(player, direction, position, side);
    if (player.TryGetComponent<NetworkTransform>(out var networkTransform))
    {
        networkTransform.Teleport(target, player.transform.rotation, player.transform.localScale);
    }
    else
    {
        player.transform.position = target;
    }
}
```

### DESPUÉS — `MapManager.TeleportPlayer`

```csharp
public void TeleportPlayer(
    Player player,
    Vector2Int newPos)
{
    player.CompleteRabbitTeleportServerRpc();
}
```

### DESPUÉS — `MapManager.ApplyRabbitTeleportVisual`

```csharp
public void ApplyRabbitTeleportVisual(Player player, Vector2Int position)
{
    if (player == null ||
        position.x < 0 || position.x >= mapWidth ||
        position.y < 0 || position.y >= mapHeight ||
        map[position.y, position.x] == null)
        return;

    Vector3 target = map[position.y, position.x]
        .GetPlayerTpPosition(player == player1);

    if (player.TryGetComponent<NetworkTransform>(out var networkTransform))
    {
        networkTransform.Teleport(target, player.transform.rotation, player.transform.localScale);
    }
    else
    {
        player.transform.position = target;
    }
}
```

### Diferencias y funcionamiento

La posición visual ahora se aplica desde RPC dirigida al propietario, después de que el servidor acepte y actualice `NetworkMapPos`. Los métodos comprueban nulo, límites y existencia de la zona. Si hay `NetworkTransform`, usan `Teleport`; en su ausencia, asignan `transform.position`.

`ClientNetworkTransform` no se modificó: hereda de `NetworkTransform` y su `OnIsServerAuthoritative()` retorna `false`, por lo que la configuración del transform es client-authoritative. La coordenada lógica, en cambio, es una `NetworkVariable` con escritura server-only.

### Qué problema evita y efecto en el juego

Se evita que esta ruta mueva visualmente al jugador antes de que el servidor acepte la posición lógica. Continúan usándose los puntos de entrada y teletransporte definidos por las zonas.

**Dependencia/límite:** que el `Teleport` se replique correctamente depende de la configuración real del prefab y NGO. No se verificó en una sesión host/cliente. La función actual `TeleportPlayer` conserva el parámetro `newPos`, pero su cuerpo ya no lo usa: la posición aprobada está en el pendiente del servidor.

---

## 4. Sincronización de descubrimientos

### ANTES — `Player.UpdateDiscoveredZonesStatsRpc`

```csharp
[Rpc(SendTo.Server)]
public void UpdateDiscoveredZonesStatsRpc(Vector2Int position)
{
    bool isNew = discoveredZonesStats.Add(position);

    if (!isNew)
        return;

    Stats.SaveStats(StatsType.DiscoveredZones, 1);
}
```

### ANTES — llamada en `MapManager.CreatePlayerZone`

```csharp
if (player.IsOwner)
{
    if (chests.Length > 0)
        chests[0].chestUI.SetInventory(
            zoneData.chestInventory);

    if (player.discoveredZones.Add(position))
        player.UpdateDiscoveredZonesStatsRpc(position);
}
```

### DESPUÉS — `Player.UpdateDiscoveredZonesStatsRpc`

```csharp
[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
public void UpdateDiscoveredZonesStatsRpc(
    Vector2Int position,
    RpcParams rpcParams = default)
{
    if (!IsServer ||
        rpcParams.Receive.SenderClientId != OwnerClientId ||
        position != NetworkMapPos.Value ||
        position.x < 0 || position.x >= MapManager.mapWidth ||
        position.y < 0 || position.y >= MapManager.mapHeight ||
        MapManager.Instance.map[position.y, position.x] == null)
        return;

    // This set on the server is the authority used by rabbit
    // teleport validation; the client's local set remains UI state.
    discoveredZones.Add(position);

    bool isNew = discoveredZonesStats.Add(position);

    if (!isNew)
        return;

    Stats.SaveStats(StatsType.DiscoveredZones, 1);
}
```

El punto de llamada de `MapManager.CreatePlayerZone` permanece igual que el fragmento anterior.

### Diferencias y funcionamiento

Antes, la RPC solo deduplicaba y guardaba la estadística; no incorporaba la posición a `discoveredZones` en el servidor. Ahora requiere Owner/remitente coincidente, igualdad con `NetworkMapPos.Value`, coordenadas en límites y celda existente. Después agrega la zona al conjunto de la instancia que ejecuta la RPC en servidor, y continúa actualizando la estadística una sola vez.

### Qué problema evita y efecto en el juego

El servidor tiene ahora un conjunto de descubrimientos para usarlo al validar `CanRabbitTeleportTo`, mientras el `HashSet` local continúa alimentando la UI.

**Límite importante:** `UnlockDiscoveredZone` añade algunas zonas al conjunto local de ambos jugadores, pero no llama a esta RPC. No se demuestra que esos desbloqueos iniciales estén sincronizados con el conjunto servidor; la interfaz podría mostrar un destino que el servidor rechaza.

---

## 5. Teletransporte del conejo

### ANTES — `RabbitMapUI.TpToZone`

```csharp
public void TpToZone()
{
    if (!player.CanRabbitTeleport())
        return;

    player.StartRabbitTeleportCooldown();

    CloseMap();

    player.ReproduceSFXSoundClientRpc(SFXType.Teleport);

    UIManager.Instance.PlayZoneTransition(
        () =>
        {
            MapManager.Instance.TeleportPlayer(
                player,
                zoneToTp
            );
        },
        player
    );
}
```

### ANTES — `MapManager.TeleportPlayer`

```csharp
public void TeleportPlayer(
    Player player,
    Vector2Int newPos)
{
    Vector3 tpPos = map[newPos.y, newPos.x].GetPlayerTpPosition(player == player1);

    player.transform.position = tpPos;

    player.SetNetworkMapPosServerRpc(
        newPos,
        Direction.East,
        false
    );
}
```

### DESPUÉS — `RabbitMapUI.TpToZone`

```csharp
public void TpToZone()
{
    if (!player.CanRabbitTeleport())
        return;

    CloseMap();
    player.StartRabbitTeleportCooldown();
    player.BeginRabbitTeleportServerRpc(zoneToTp);

    player.ReproduceSFXSoundClientRpc(SFXType.Teleport);

    UIManager.Instance.PlayZoneTransition(
        () =>
        {
            MapManager.Instance.TeleportPlayer(
                player,
                zoneToTp
            );
        },
        player
    );
}
```

### DESPUÉS — `Player.BeginRabbitTeleportServerRpc`

```csharp
[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
public void BeginRabbitTeleportServerRpc(
    Vector2Int requestedPosition,
    RpcParams rpcParams = default)
{
    if (!IsServer ||
        rpcParams.Receive.SenderClientId != OwnerClientId ||
        State.Value != PlayerState.Normal ||
        Time.time < nextRabbitTeleportTime ||
        rabbitTeleportPending ||
        !CanRabbitTeleportTo(requestedPosition))
        return;

    nextRabbitTeleportTime = Time.time + rabbitTeleportCooldown;
    pendingRabbitTeleportPosition = requestedPosition;
    rabbitTeleportPending = true;
    pendingRabbitTeleportDeadline = Time.time + 30f;
    State.Value = PlayerState.Transitioning;
}
```

### DESPUÉS — `Player.CanRabbitTeleportTo`

```csharp
private bool CanRabbitTeleportTo(Vector2Int position)
{
    if (position == NetworkMapPos.Value ||
        position.x < 0 || position.x >= MapManager.mapWidth ||
        position.y < 0 || position.y >= MapManager.mapHeight ||
        !discoveredZones.Contains(position))
        return false;

    ZoneData destination = MapManager.Instance.map[position.y, position.x];
    if (destination == null ||
        destination.type is ZoneType.HorizontalRiver or ZoneType.VerticalRiver)
        return false;

    return MapManager.Instance.owl == null ||
           MapManager.Instance.owl.IsZoneCursed(NetworkMapPos.Value) ==
           MapManager.Instance.owl.IsZoneCursed(position);
}
```

### DESPUÉS — `Player.CompleteRabbitTeleportServerRpc`

```csharp
[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
public void CompleteRabbitTeleportServerRpc(RpcParams rpcParams = default)
{
    if (!IsServer ||
        rpcParams.Receive.SenderClientId != OwnerClientId ||
        !rabbitTeleportPending ||
        Time.time >= pendingRabbitTeleportDeadline ||
        (State.Value != PlayerState.Transitioning &&
         State.Value != PlayerState.Normal) ||
        !CanRabbitTeleportTo(pendingRabbitTeleportPosition))
        return;

    Vector2Int acceptedPosition = pendingRabbitTeleportPosition;
    rabbitTeleportPending = false;
    NetworkMapPos.Value = acceptedPosition;
    ApplyRabbitTeleportClientRpc(
        acceptedPosition,
        RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));

    if (returnToNormalPending)
    {
        returnToNormalPending = false;
        State.Value = PlayerState.Normal;
    }
}
```

### DESPUÉS — RPC visual del conejo

```csharp
[Rpc(SendTo.SpecifiedInParams)]
private void ApplyRabbitTeleportClientRpc(Vector2Int position, RpcParams rpcParams = default)
{
    MapManager.Instance.ApplyRabbitTeleportVisual(this, position);
}
```

### Diferencias y funcionamiento

La UI ahora envía al servidor el destino al iniciar. El servidor valida propiedad/remitente, estado, cooldown, ausencia de otro pendiente y las reglas de `CanRabbitTeleportTo`. Guarda el destino como `pendingRabbitTeleportPosition`; la RPC final no recibe ni acepta coordenada nueva. En la finalización se vuelve a revisar el pendiente, plazo, estado y reglas; luego se actualiza `NetworkMapPos` y se ordena la colocación visual al propietario.

`CanRabbitTeleportTo` exige destino diferente del actual, dentro de límites, descubierto en el conjunto servidor, zona existente y no río. Si hay `owl`, origen y destino deben tener el mismo resultado de `IsZoneCursed`.

### Qué problema evita y efecto en el juego

Antes, la coordenada proporcionada por el flujo de UI se usaba para mover el Transform y actualizar posición sin validación específica server-side del conejo. Ahora el servidor valida y conserva el destino aprobado entre inicio y final. Se mantienen la animación, el cooldown configurado de 60 segundos, la exclusión de ríos y la regla de paridad de maldición.

**Límites/inconsistencias:** la UI inicia cooldown local antes de conocer la decisión del servidor; si este rechaza, el cliente puede mostrar cooldown igualmente. El servidor consume el cooldown al aceptar inicio, aunque no llegue finalización; el timeout de 30 s no lo revierte. `CloseMap()` solicita `Normal` antes de `BeginRabbitTeleportServerRpc`, que exige que el servidor ya vea `Normal`; el orden de procesamiento necesita prueba en runtime. Además, las zonas desbloqueadas localmente por `UnlockDiscoveredZone` pueden faltar en el conjunto servidor.

---

## 6. `SwampNetwork.ShowUIToUserCoroutine`

### ANTES

```csharp
public IEnumerator ShowUIToUserCoroutine(ItemType[] items, int[] amount, Player player)
{
    while (player.State.Value == PlayerState.Transitioning)
    {
        yield return null;
    }

    ShowItemsStolenToUserClientRpc(items, amount, RpcTarget.Single(player.OwnerClientId, RpcTargetUse.Temp));

    player.SetNewStateRpc(PlayerState.InSwamp);
}
```

### DESPUÉS

```csharp
public IEnumerator ShowUIToUserCoroutine(ItemType[] items, int[] amount, Player player)
{
    while (player.State.Value == PlayerState.Transitioning)
    {
        yield return null;
    }

    ShowItemsStolenToUserClientRpc(items, amount, RpcTarget.Single(player.OwnerClientId, RpcTargetUse.Temp));

    player.SetStateFromServer(PlayerState.InSwamp);
}
```

### Método relacionado sin cambios — `ShowItemsStolenToUserClientRpc`

```csharp
[Rpc(SendTo.SpecifiedInParams)]
private void ShowItemsStolenToUserClientRpc(
    ItemType[] items,
    int[] amount,
    RpcParams rpcParams = default)
{
    Player localPlayer = MapManager.Instance.GetLocalPlayer();

    localPlayer.SetLocalState(PlayerState.InSwamp);

    swampDialogue.ShowStolenItems(items, amount);
}
```

### Diferencias y funcionamiento

La coroutine sigue esperando que `State` deje `Transitioning` y sigue enviando la UI al dueño. La única línea funcional sustituida cambia la llamada a la RPC cliente→servidor por `SetStateFromServer`, una asignación local protegida por `IsServer`.

### Qué problema evita y efecto en el juego

El servidor deja de intentar utilizar una RPC de petición del dueño para establecer estado en el Player remoto. `InSwamp` se establece desde la autoridad y la UI continúa enviándose al propietario.

**Límite:** no se espera confirmación de que la UI haya aparecido; solo se encola la llamada y después se establece el estado.

---

## Métodos relacionados que no cambiaron

- `MapManager.CanSwapZone` mantiene la comprobación previa del flujo de juego; `TryGetAdjacentPosition` añade comprobaciones en la ruta server-side.
- `MapManager.CreatePlayerZone` conserva la llamada a `UpdateDiscoveredZonesStatsRpc`; cambió el contenido/validación de esa RPC.
- `Player.CanRabbitTeleport`, `GetRabbitTeleportRemainingTime` y `StartRabbitTeleportCooldown` siguen apoyando la UI/cooldown local. La autoridad server-side está en `BeginRabbitTeleportServerRpc`.
- `ClientNetworkTransform` no se modificó; su override devuelve `false` desde `OnIsServerAuthoritative()`.
- `SwampNetwork.ShowItemsStolenToUserClientRpc` no se modificó; solo cambió la escritura server-side de `InSwamp`.

## Verificación

La compilación `dotnet build Assembly-CSharp.csproj --no-restore` ejecutada previamente terminó con 0 errores y 0 advertencias. No se ejecutó una sesión host/cliente; ownership en runtime, replicación de `ClientNetworkTransform`, orden de RPC, descubrimientos iniciales y tiempos de transición/cooldown requieren pruebas en Unity.

## Seguimiento tras la prueba del host

Después de la prueba descrita por el usuario se hicieron dos ajustes en `Player.cs`:

1. Se separó el cooldown local de presentación del cooldown autoritativo del servidor. `CanRabbitTeleport`, `GetRabbitTeleportRemainingTime` y `StartRabbitTeleportCooldown` usan ahora `nextLocalRabbitTeleportTime`; `BeginRabbitTeleportServerRpc` sigue validando y actualizando `nextRabbitTeleportTime`. Esto evita que el host adelante el mismo campo de cooldown que el servidor comprueba al recibir su solicitud.
2. `BeginRabbitTeleportServerRpc` acepta ahora el estado server-side `Normal` o `RabbitMapUI`. Así no depende de que la llamada de `CloseMap()` haya cambiado ya el estado replicado antes de que llegue la solicitud de inicio. Tras aceptar, el servidor sigue cambiando el estado a `Transitioning`.

Estos ajustes no resuelven ni verifican otros posibles rechazos, como que el destino no figure en el conjunto `discoveredZones` del servidor. La compilación posterior a estos ajustes no pudo ejecutarse: volvió a faltar `Temp/obj/Assembly-CSharp/project.assets.json`; no se ejecutó `dotnet restore`.
