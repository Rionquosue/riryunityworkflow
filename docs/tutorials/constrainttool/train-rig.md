# Tutorial: Constraint Tools' Train

Animate a bone chain (a tail, ears, hair) so it slides onto physics-driven
copies of itself, one bone after another, driven by a single float.

Requires the VRChat Avatars SDK 3.7.0 or newer. Without it, the menu entries
show **VRCSDK not found**.

## 1. Open the window on the chain

Right-click the first bone of the chain in the Hierarchy (the one closest to the
root) and choose **RiryTools > General Tools > Constraint Tools > Train**. To fill in the last bone
too, Ctrl/Cmd-click it first so both are selected.

You can also choose **Tools > RiryTools > General Tools > Constraint Tools**, open the **Train** tab, and drag the bones
into **Start (RB1)** and **End**. **Avatar root** fills itself in with the
avatar's Animator.

## 2. Make the target chains

1. Pick **Start position**: **None** keeps each bone at rest until the train
   reaches it; **All** takes one object every bone is held at; **Per bone**
   lists one field per bone once the real chain is assigned. Start objects must
   be inside the avatar root and not part of the real bone chain.
2. Set **Physics chains** to how many chains the bones should travel through (1
   to 5).
3. Leave **Add endpoints** on so each physics chain gets an end bone for the
   physics component.
4. Click **Generate all missing chains**. This creates `Phys1_`, `Phys2_` ...
   copies of the chain beside it. You can also use **Generate** on a single row,
   or drag in chains you made yourself.
5. Add your physics components (for example VRC PhysBones) to the `Phys` chains.

The real chain's **End** bone is where the train stops: it isn't constrained, and
each bone stops one physics chain bone further along than its own position.

## 3. Tune the timing

- **Train end** is the value where the train ends: every bone has arrived on
  physics chain 1. **Default** resets it.
- **Chain 2 end**, **Chain 3 end** and so on are the values where every bone
  has arrived on that physics chain. They appear with two or more chains.
- **Train step curve** shapes each bone's move from one target to the next.
- **Chain blend curve** shapes the move from one physics chain to the next.

## 4. Build it

1. Click **Set up constraints**. Each bone gets a VRC Parent Constraint,
   switched off with every source at 0, and the bones stay at rest, so the
   avatar looks the same until the clip plays.
2. Click **Build animation** and save the clip. It is offered in
   `Assets/RiryTools` by default.
3. In your Animator, put the clip in a state, turn on **Motion Time**, and drive
   it with your float parameter. The clip switches the constraints on.

## 5. Check it

Open the clip in the Animation window and scrub it to see the bones move. Physics
do not run in Edit Mode, so check the final motion in Play Mode.

## 6. Keep it in the prefab

On a prefab instance in a scene, the new chains and constraints are scene
overrides until saved:

- **Save as Prefab Overrides** writes them into the prefab.
- If the avatar is an FBX (which cannot hold overrides), the button reads
  **Save to `<name>_ROOT.prefab`**: it saves a prefab variant beside the FBX and
  connects the scene object to it. The variant takes every change on the instance,
  not only the train. Save the scene afterwards.

You can also do all of this directly in Prefab Mode.
