# Reusing in-game objects instead of rebuilding them

**Applies to: every CRACK mod.** Written after the AUTO-SEDATE card reader in
`CRACK-EggstendedPlay`, where most of the build time went into rebuilding something the
game already had, and the last of it went into fighting the game for control of a text
label.

The short version: **reuse the object, replace only the behaviour.**

When a mod needs a device, machine, UI panel, prompt or animation that the game already
shows somewhere, the game asset is not just art — it is a working component with
transforms, sounds, state and events. Cloning it and stripping its behaviour gets you all
of that for free. Building a lookalike out of primitives gets you none of it, and the
difference is visible in game immediately.

---

## 1. The rule, with the example that taught it

The bypass device needed to be a card reader: a housing with a screen, a badge slot, an
insert animation, and a prompt. What shipped is the game's own `BadgeReader` prefab,
cloned, with the networked/gameplay components stripped and one custom `Interactable`
driving it.

What came free from the prefab, without writing any of it:

| Prefab piece | What it gave us |
|---|---|
| `displayOff` / `displayOn` / `displayError` | three-state screen, already positioned and lit |
| `playerNameText` (`TMP_Text`) | the screen's text widget, already styled and sized |
| `slideInStart` / `slideInEnd` (`Transform`) | exact badge-insert path, correct for the housing |
| `insertSound`, `removeSound`, `accessGrantedSound`, `accessDeniedSound`, `readLoopSound` | the beeps and the read-loop hum |
| its collider | an interaction volume that feels right at desk height |

Rebuilding that from primitives took two earlier attempts and looked wrong both times: a
flat grey box with a floating label, then a lighter box with a duplicate screen. The
lesson is not "prefabs are nice", it is that a prefab encodes dozens of decisions (scale,
material, audio, collider, transforms) that a mod author cannot infer.

## 2. The display-text lesson (the expensive one)

This is the part worth reading twice. `BadgeReader.SetDisplayState(bool on)` does **two**
things — it is not just a visibility toggle:

```csharp
// BadgeReader.cs (decompiled Assembly-CSharp)
public void SetDisplayState(bool on)
{
    bool flag = on && displayError != null && tempResult == BadgeAccessResult.Denied && !string.IsNullOrEmpty(tempMessage);
    if (displayOff != null)   displayOff.SetActive(!on);
    if (displayOn != null)    displayOn.SetActive(on && !flag);
    if (displayError != null) displayError.SetActive(flag);

    if (playerNameText != null)
    {
        if (!string.IsNullOrEmpty(tempMessage))
            playerNameText.text = LocalizedSyncedString.Localize(tempMessage);
        else if (on && SignedInPlayer != null && ...)
            playerNameText.text = LocalizationManager.Get("BadgeReader_HelloPlayer", steamName);   // "Hello\n{0}"
        else if (on && SignedInPlayer != null)
            playerNameText.text = LocalizationManager.Get("Player_DefaultName", index + 1);
        else
            playerNameText.text = LocalizationManager.Get("BadgeReader_InsertCard");              // "Insert\nCard"
    }
    this.OnDisplayStateChanged?.Invoke(on);
}
```

Consequences that cost real debugging time:

1. **Every call to `SetDisplayState` overwrites your text.** Calling it to switch the
   screen on also stamps "Insert Card" (or "Hello {player}") over whatever you wrote.
   Whatever you set the label to must be set *after* it, in the same frame. This is the
   whole reason `PuzzleBypassReader.Init` calls `SetDisplayState(true)` and then
   `Refresh(force: true)` — the order is deliberate, not incidental.
2. **Stripping the networking does *not* make you the only writer.** This is the trap that
   bit this mod twice. `IdBadge` holds a `BadgeReader` reference and drives the display
   during the insert/return tween:

   ```csharp
   IdBadge.UpdateInsertTween()   -> currentReader.SetDisplayState(on: true);   // badge lands
   IdBadge.UpdateReturnTween()   -> currentReader.SetDisplayState(on: false);  // badge pulled out
   ```

   So inserting a badge stamped "Insert Card" over the price (flicker #1) and returning it
   switched the screen **off** — the placeholder text returned while the device went dark,
   and nothing in the mod ever turned it back on. Both happen with a clone that has no
   `NetworkIdentity` at all, because `IdBadge` does not need the network to call a public
   method on the reader it was handed.
3. **A live networked reader has yet another writer.** `UpdateDisplay()` — which calls
   `SetDisplayState(SignedInPlayer != null || tempMessage != "")` — runs from the sync-var
   hooks `OnTempMessageChanged` / `OnTempResultChanged` and from sign-in changes.
4. **So find every caller, not the owner.** Before deciding "I control this display", run
   grep the decompiled assembly for `.SetDisplayState(` and read each hit. The calls that
   matter are in *other* classes: `IdBadge` for any reader a badge can be inserted into,
   `BadgeReader` itself for the networked case.
5. **Then listen instead of racing.** `SetDisplayState` ends with
   `OnDisplayStateChanged?.Invoke(on)` — after the text and the `displayOn`/`displayOff`
   state are set — so one subscription covers every writer, including the game's:

```csharp
reader.OnDisplayStateChanged += on => { if (!on) reader.SetDisplayState(true); Refresh(force: true); };
```

   Guard the handler with a "currently syncing" flag (the `SetDisplayState(true)` above
   re-enters the event) and unsubscribe in `OnDestroy`. A Harmony postfix on
   `SetDisplayState` achieves the same thing, but the event is public, afterwards, and not
   version-fragile. Note the second half of the handler: the game switches the display
   **off** when the badge leaves, which is right for a sign-in station and wrong for a
   service device — re-assert `true` if the device should stay lit.
6. **`ServerShowTemporaryMessage` cannot drive a stripped proxy.** It is `[Server]`, bails
   with a warning when `NetworkServer.active` is false, and writes the `NetworktempMessage`
   SyncVar — it needs a `NetworkIdentity` and a connection to reach a client. On a local
   visual clone it does nothing. A local display needs a local timer (the bypass uses
   `_boughtUntil`), which is the case where hand-rolling is correct.
7. **The label is private.** `playerNameText` is a private `TMP_Text`; access it with
   `GetComponentInChildren<TMP_Text>(true)` on the cloned visual rather than by reflection.
   Keep a handle after the clone — the widget is inside the prefab, not the prefab root.
8. **Localised placeholders are multi-line.** `BadgeReader_InsertCard` is `Insert\nCard`
   in English. Screen width is fixed; write your own text with an explicit `\n`
   (`"AUTO-SEDATE\n$50"`) instead of relying on wrapping.
9. **`displayError` is state, not colour.** It activates whenever `tempResult == Denied`
   and a temp message is present. Do not treat a red screen as "the mod broke something".

Reusable summary: **find the method that writes the text widget, then find every caller of
it across the assembly — the game usually drives it from a different class than the one
that owns it. Subscribe to the event it raises after the write, and re-assert any state the
game turns off that your object needs left on.**

## 3. Cloning a prefab that is live in the scene

Cloning an **active** object with a `NetworkIdentity` registers a duplicate scene id;
Mirror deletes the copy within a frame, which looks like "my prop vanished".

```csharp
template.gameObject.SetActive(false);   // 1. deactivate the source
GameObject copy = Object.Instantiate(template.gameObject);
template.gameObject.SetActive(true);    // 2. restore it immediately
// 3. strip gameplay: NetworkIdentity, NetworkBehaviour, BadgeReaderInteractable, colliders
// 4. parent, position, THEN activate
copy.SetActive(true);                   // 5. a child does not follow an activating parent
```

Step 5 is not optional: an inactive child stays inactive when its parent activates.

## 4. Placement: copy an existing pair, do not compute from the station root

`ComputerStation` may have a **null** `badgeReader`, and its root sits on the floor, so
`station.transform.position + offset` puts the prop in the wrong place. What worked:
take another station's `monitor → reader` offset in that station's local space and apply
the same offset to the target station. Position and facing then match the game's own layout
for free. Leave config knobs to nudge in the *reader's own* frame (right = toward the
monitor, forward = toward the desk edge), plus a debug key that drops the prop at the
crosshair.

## 5. Prompts: subclass `Interactable`, put dynamic text in the localisation postfix

`Interactable` is the game's interaction contract:

```csharp
public abstract class Interactable : MonoBehaviour
{
    public virtual string PromptKey => "Prompt_Interact";
    public virtual bool CanInteract(PlayerItemHolder holder) => true;
    public abstract void Interact(PlayerItemHolder holder);
}
```

- Override `PromptKey` and return a key, e.g. `"Prompt_PuzzleBypass"`.
- Override `CanInteract` for availability — the game then shows/hides the prompt for you.
- For a **dynamic** prompt (a price, a count), postfix `LocalizationManager.GetText` and
  return the string for that key. Do **not** add a world-space label, a billboard, or a
  second screen; the game's own prompt already has the right font, contrast and position.
- Add sibling keys (`Reason_*`, `Tip_*`) through the same postfix instead of hard-coding
  messages in UI code.

## 6. Animation: let the game's component animate its own objects

The badge insert is `IdBadge`'s own tween, targeted at the reader's real slot transforms:

```csharp
badge.InsertIntoReader(reader);   // tween into reader.SlideInStart/SlideInEnd
badge.ReturnFromReader();         // tween back out
float dwell = badge.InsertDuration;   // = approachDuration + slideDuration
```

Do not lerp the badge by hand, and do not create a mod-owned badge visual — the game's
`IdBadge` is the object the player is holding, so the animation is already correct and
already parented the way the hand expects.

Same pattern elsewhere: `BadgeReader.ServerShowTemporaryMessage(message, duration, result)`
exists for transient screen text, and `SignedInPlayer` / `HasBadgeAuthoritative` expose the
state you would otherwise track yourself.

## 7. Checklist before building any prop or panel

1. Does the decompiled assembly already have a class for this? (`grep` the class name, then
   look for a prefab that carries it — `FindObjectsByType<T>` in the running game is the
   fastest inventory.)
2. If yes, is there a **public API or event** for the one thing you need to change? Check
   for `public void`, `Action`/`event`, `SyncVar` hooks before touching private fields.
3. Does it own a text widget? Find the writer method, then decide whether it is live
   (drive its event) or stripped and disabled (you own the only write path — see § 2).
4. Does it own sounds, transforms or colliders you would otherwise have to fake?
5. Does it have a `NetworkIdentity`? If so, clone it deactivated (§ 3).
6. Can the prompt/localisation system carry your dynamic string (§ 5)?
7. Only after all of that: write code.

## 8. What you still write yourself

Reusing the object does not mean reusing the feature. In the bypass device the mod still
owned:

- the interaction logic, price tiers and server-side validation (distance, warning state,
  funds), because the game has no such purchase;
- a hand-serialised Mirror request/response pair (no weaver in this assembly);
- the text content and the refresh cadence;
- the fallback primitive prop, used only when no `BadgeReader` exists to clone.

That is the correct split: **the game supplies the object, the mod supplies the behaviour.**
