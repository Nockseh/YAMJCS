using Barotrauma.Networking;
using HarmonyLib;
using FarseerPhysics;
using Ladder = Barotrauma.Items.Components.Ladder;

namespace YAMJCS;

internal static class RaptorGait {
    internal readonly record struct Gait (
        float Center,
        float FrontReach,
        float KneeForward,
        float KneeFold,
        float KneeTorque,
        float FoldTorque
    );
    
    internal static readonly Gait Walk = new (
        Center: 25f,
        FrontReach: 1f,
        KneeForward: 60f,
        KneeFold: 120f,
        KneeTorque: 3f,
        FoldTorque: 3f
    );
    internal static readonly Gait Run = new (
        Center: -25f,
        FrontReach: 0.75f,
        KneeForward: 90f,
        KneeFold: 120f,
        KneeTorque: 10f,
        FoldTorque: 10f
    );
    
    private const float IdleCenter = 50f; // ragdoll px, where the feet rest when standing still

    internal static bool Applies(FishAnimController anim) =>
        YAMJConfig.AnimOverrideEnabled && YAMJ.IsPlayerRaptor(anim.Character) && !anim.InWater && !anim.IsClimbing && anim.CanWalk;

    internal static Gait Current(FishAnimController anim) {
        float currentSpeed = Math.Abs(anim.movement.X);
        float walkSpeed = Math.Max(anim.WalkParams.MovementSpeed, 0.01f);
        float runSpeed = Math.Max(anim.RunParams.MovementSpeed, walkSpeed + 0.01f);
        float moveT = Math.Clamp(currentSpeed / walkSpeed, 0f, 1f);
        float t = Math.Clamp((currentSpeed - walkSpeed) / (runSpeed - walkSpeed), 0f, 1f);

        float Lerp(float a, float b) => MathHelper.Lerp(a, b, t);
        
        return new Gait (
            Center: MathHelper.Lerp(IdleCenter, Lerp(Walk.Center, Run.Center), moveT),
            FrontReach: Lerp(Walk.FrontReach, Run.FrontReach),
            KneeForward: Lerp(Walk.KneeForward, Run.KneeForward),
            KneeFold: Lerp(Walk.KneeFold, Run.KneeFold),
            KneeTorque: Lerp(Walk.KneeTorque, Run.KneeTorque),
            FoldTorque: Lerp(Walk.FoldTorque, Run.FoldTorque)
        );
    }
    
    
    
    internal static float ExtraStepOffset(FishAnimController anim, bool leftFoot) {
        Gait gait = Current(anim);
        float offset = ConvertUnits.ToSimUnits(gait.Center) * anim.RagdollParams.JointScale;

        // vanilla cycle term (left foot +, right foot -), facing-relative: > 0 while the foot is ahead
        if (Math.Abs(anim.TargetMovement.X) > 0.01f && anim.StepSize is Vector2 stepSize) {
            float side;
            if (leftFoot) {
                side = 1f;
            } else {
                side = -1f;
            }
            float cycle = side * MathF.Cos(anim.WalkPos) * stepSize.X * 3f * anim.Dir;
            if (cycle > 0f) { offset += cycle * (gait.FrontReach - 1f); }
        }
        return offset;
    }
    
    private static float SwingWeight(FishAnimController anim, bool leftFoot) {
        if (Math.Abs(anim.TargetMovement.X) <= 0.01f) { return 0f; }
        float side;
        if (leftFoot) {
            side = 1f;
        } else {
            side = -1f;
        }
        return Math.Max(0f, side * MathF.Sin(anim.WalkPos));
    }

    private static Vector2 AnchorOn(LimbJoint joint, Limb limb) {
        if (joint.LimbA == limb) {
            return joint.WorldAnchorA;
        } else {
            return joint.WorldAnchorB;
        }
    }

    internal static void DriveLeg(FishAnimController anim, in Gait g, LimbType thighType, LimbType calfType, bool leftFoot) {
        float weight = SwingWeight(anim, leftFoot);
        if (weight <= 0f) { return; }
        
        //find limbs
        Limb? thigh = anim.GetLimb(thighType);
        Limb? calf = anim.GetLimb(calfType);
        if (thigh is null || calf is null) { return; }
        
        //find joints
        LimbJoint? hip = null, knee = null, ankle = null;
        foreach (LimbJoint joint in anim.LimbJoints) {
            if (joint is null || joint.IsSevered) { continue; }
            bool hasThigh = joint.LimbA == thigh || joint.LimbB == thigh;
            bool hasCalf = joint.LimbA == calf || joint.LimbB == calf;
            if (hasThigh && hasCalf) { knee = joint; }
            else if (hasThigh) { hip = joint; }
            else if (hasCalf) { ankle = joint; }
        }
        if (hip is null || knee is null || ankle is null) { return; }
        
        //measure
        float dir = anim.Dir;
        Vector2 thighDir = AnchorOn(knee, thigh) - AnchorOn(hip, thigh);
        Vector2 calfDir = AnchorOn(ankle, calf) - AnchorOn(knee, calf);
        if (thighDir.LengthSquared() < 1e-6f || calfDir.LengthSquared() < 1e-6f) { return; }

        float thighAngle = MathF.Atan2(thighDir.X * dir, -thighDir.Y);
        float cross = thighDir.X * calfDir.Y - thighDir.Y * calfDir.X;
        float fold = -MathF.Atan2(cross, Vector2.Dot(thighDir, calfDir)) * dir;

        // move
        float thighDelta = (MathHelper.ToRadians(g.KneeForward) - thighAngle) * dir;
        thigh.body.SmoothRotate(thigh.body.Rotation + thighDelta, g.KneeTorque * weight, wrapAngle: false);

        float calfDelta = -(MathHelper.ToRadians(g.KneeFold) - fold) * dir;
        calf.body.SmoothRotate(calf.body.Rotation + calfDelta, g.FoldTorque * weight, wrapAngle: false);
    }
}

internal static class RaptorClimb {
    private const float CenterGain = 12f;
    private const float MaxCorrection = 3f;
    private const float HeadRise = 0.8f;
    private const float HeadForce = 4f;
    private static readonly float TorsoAngle = MathHelper.ToRadians(70f);
    private const float TorsoTorque = 50f;

    internal static bool Applies(AnimController anim) =>
        anim is FishAnimController && anim.IsClimbing && YAMJ.IsPlayerRaptor(anim.Character);

    private static Vector2 LadderTop(AnimController anim, Item ladderItem) {
        Vector2 pos = ConvertUnits.ToSimUnits(ladderItem.Rect.X + ladderItem.Rect.Width / 2f, ladderItem.Rect.Y);
        Hull? currentHull = anim.CurrentHull;
        if (currentHull is null && ladderItem.Submarine is not null) {
            pos += ladderItem.Submarine.SimPosition;
        } else if (currentHull?.Submarine is not null && currentHull.Submarine != ladderItem.Submarine && ladderItem.Submarine is not null) {
            pos += ladderItem.Submarine.SimPosition - currentHull.Submarine.SimPosition;
        } else if (currentHull?.Submarine is not null && ladderItem.Submarine is null) {
            pos -= currentHull.Submarine.SimPosition;
        }
        return pos;
    }

    private static Ladder? GetLowestNearbyLadder(Character character, Ladder current, float threshold = 16f) {
        foreach (Ladder other in Ladder.List) {
            if (other == current || !other.Item.IsInteractable(character)) { continue; }
            if (Math.Abs(other.Item.WorldPosition.X - current.Item.WorldPosition.X) > threshold) { continue; }
            if (other.Item.WorldPosition.Y > current.Item.WorldPosition.Y) { continue; }
            if (current.Item.WorldRect.Y - current.Item.Rect.Height - other.Item.WorldRect.Y > threshold) { continue; }
            return other;
        }
        return null;
    }

    internal static void HoldOnLadder(FishAnimController anim) {
        Character character = anim.Character;
        if (character.SelectedSecondaryItem?.GetComponent<Ladder>() is not { } ladder) { return; }
        PhysicsBody collider = anim.Collider;
        Item ladderItem = ladder.Item;
        GroundedMovementParams p = !character.Params.ForceSlowClimbing && anim.IsMovingFast ? anim.RunParams : anim.WalkParams;
        float targetX = LadderTop(anim, ladderItem).X - 0.1f * p.ClimbBodyMoveDistance * anim.Dir;
        float subVelocityX = anim.CurrentHull is null && ladderItem.Submarine is not null ? ladderItem.Submarine.Velocity.X : 0f;
        Vector2 velocity = collider.LinearVelocity;
        velocity.X = Math.Clamp((targetX - collider.SimPosition.X) * CenterGain, -MaxCorrection, MaxCorrection) + subVelocityX;
        collider.LinearVelocity = velocity;
        collider.FarseerBody.FixedRotation = false;
        collider.AngularVelocity = MathUtils.GetShortestAngle(collider.Rotation, 0f) * 60f;
    }
    
    //this whole fucking thing is ripped from vanilla. edits marked with //edited
    internal static void Update(FishAnimController anim) {
        Character character = anim.Character;
        Ladder? ladder = character.SelectedSecondaryItem?.GetComponent<Ladder>();
        if (character.IsIncapacitated) {
            anim.Anim = AnimController.Animation.None;
            return;
        }
        if (ladder == null) {
            anim.StopClimbing();
            return;
        }
        anim.onGround = false;
        anim.IgnorePlatforms = true;
        bool climbFast = !character.Params.ForceSlowClimbing && anim.IsMovingFast;
        GroundedMovementParams animParams = climbFast ? anim.RunParams : anim.WalkParams;
        bool slide = anim.targetMovement.Y < -0.1f; //edited: removed speed requirement for sliding
        float maxClimbingSpeed = climbFast && !character.Params.ForceSlowClimbing ? anim.RunParams.ClimbSpeed : anim.WalkParams.ClimbSpeed;
        Vector2 tempTargetMovement = anim.TargetMovement;
        tempTargetMovement.Y = Math.Clamp(tempTargetMovement.Y, slide ? -animParams.SlideSpeed : -maxClimbingSpeed, maxClimbingSpeed * YAMJConfig.ClimbSpeedMultiplier); //edited: half upward speed
        anim.movement = MathUtils.SmoothStep(anim.movement, tempTargetMovement, 0.3f);
        Limb? leftFoot = GetClimbingLimb(LimbType.LeftFoot);
        Limb? rightFoot = GetClimbingLimb(LimbType.RightFoot);
        Limb? head = GetClimbingLimb(LimbType.Head);
        Limb? torso = GetClimbingLimb(LimbType.Torso);
        Limb? leftHand = GetClimbingLimb(LimbType.LeftHand) ?? GetClimbingLimb(LimbType.LeftArm);
        Limb? rightHand = GetClimbingLimb(LimbType.RightHand) ?? GetClimbingLimb(LimbType.RightArm);
        Vector2 ladderSimPos = ConvertUnits.ToSimUnits(ladder.Item.Rect.X + ladder.Item.Rect.Width / 2f, ladder.Item.Rect.Y);
        Vector2 ladderSimSize = ConvertUnits.ToSimUnits(ladder.Item.Rect.Size.ToVector2());
        Ladder? lowestNearbyLadder = GetLowestNearbyLadder(character, ladder);
        if (lowestNearbyLadder != null && lowestNearbyLadder != ladder) {
            ladderSimSize.Y = ConvertUnits.ToSimUnits(ladder.Item.WorldRect.Y - (lowestNearbyLadder.Item.WorldRect.Y - lowestNearbyLadder.Item.Rect.Size.Y));
        }
        float stepHeight = ConvertUnits.ToSimUnits(animParams.ClimbStepHeight);
        if (anim.currentHull == null && ladder.Item.Submarine != null) {
            ladderSimPos += ladder.Item.Submarine.SimPosition;
        } else if (anim.currentHull?.Submarine != null && anim.currentHull.Submarine != ladder.Item.Submarine && ladder.Item.Submarine != null) {
            ladderSimPos += ladder.Item.Submarine.SimPosition - anim.currentHull.Submarine.SimPosition;
        } else if (anim.currentHull?.Submarine != null && ladder.Item.Submarine == null) {
            ladderSimPos -= anim.currentHull.Submarine.SimPosition;
        }
        float bottomPos = anim.Collider.SimPosition.Y - anim.ColliderHeightFromFloor - anim.Collider.Radius - anim.Collider.Height / 2f;
        float torsoPos = anim.TorsoPosition ?? 0f;
        float bodyMoveForce = animParams.ClimbBodyMoveForce;
        float bodyMoveDist = animParams.ClimbBodyMoveDistance * anim.Dir;
        bool hasLostFeet = rightFoot == null && leftFoot == null && anim.GetLimb(LimbType.RightFoot, excludeSevered: false) != null && anim.GetLimb(LimbType.LeftFoot, excludeSevered: false) != null;
        if (torso != null && !hasLostFeet) {
            anim.MoveLimb(torso, new Vector2(ladderSimPos.X - 0.35f * bodyMoveDist, bottomPos + torsoPos), bodyMoveForce);
            torso.body.SmoothRotate(TorsoAngle * anim.Dir, TorsoTorque); //edited: added torso torque
        }
        if (head != null) {
            float headPos = torsoPos + HeadRise; //edited: raised head pos
            anim.MoveLimb(head, new Vector2(ladderSimPos.X - 0.2f * bodyMoveDist, bottomPos + headPos), HeadForce); //edited: changed head force
        }
        anim.Collider.MoveToPos(new Vector2(ladderSimPos.X - 0.1f * bodyMoveDist, anim.Collider.SimPosition.Y), bodyMoveForce);
        Vector2 handPos = new Vector2(ladderSimPos.X, bottomPos + torsoPos + anim.movement.Y * 0.1f - ladderSimPos.Y);
        if (climbFast) {
            handPos.Y -= stepHeight;
        }
        float handMoveForce = animParams.ClimbHandMoveForce;
        handPos.Y = Math.Min(-0.5f, handPos.Y);
        if ((!anim.Aiming || character.Inventory?.GetItemInLimbSlot(InvSlotType.RightHand)?.GetComponent<Barotrauma.Items.Components.Holdable>()?.ControlPose != true || Math.Abs(anim.movement.Y) > 0.01f) && rightHand != null) {
            anim.MoveLimb(rightHand, new Vector2(slide ? handPos.X + ladderSimSize.X * 0.75f : handPos.X, (slide ? handPos.Y + stepHeight : MathUtils.Round(handPos.Y, stepHeight * 2f)) + ladderSimPos.Y), handMoveForce);
            rightHand.body.ApplyTorque(anim.Dir * 2f);
        }
        if ((!anim.Aiming || character.Inventory?.GetItemInLimbSlot(InvSlotType.LeftHand)?.GetComponent<Barotrauma.Items.Components.Holdable>()?.ControlPose != true || Math.Abs(anim.movement.Y) > 0.01f) && leftHand != null) {
            anim.MoveLimb(leftHand, new Vector2(handPos.X - ladderSimSize.X * (slide ? 1f : 0.5f), (slide ? handPos.Y + stepHeight : MathUtils.Round(handPos.Y - stepHeight, stepHeight * 2f) + stepHeight) + ladderSimPos.Y), handMoveForce);
            leftHand.body.ApplyTorque(anim.Dir * 2f);
        }
        float stepHeightAdjustment = stepHeight * 2.7f;
        Vector2 footPos = new Vector2(handPos.X - anim.Dir * 0.05f, bottomPos + anim.ColliderHeightFromFloor - stepHeightAdjustment - ladderSimPos.Y);
        if (climbFast) {
            footPos.Y += stepHeight;
        }
        Limb? leftLeg = GetClimbingLimb(LimbType.LeftLeg);
        Limb? rightLeg = GetClimbingLimb(LimbType.RightLeg);
        if (footPos.Y > -ladderSimSize.Y - 0.2f && leftFoot != null && rightFoot != null && leftLeg != null && rightLeg != null) {
            Limb refLimb = GetClimbingLimb(LimbType.Waist) ?? GetClimbingLimb(LimbType.Torso) ?? anim.MainLimb;
            bool leftLegBackwards = Math.Abs(leftLeg.body.Rotation - refLimb.body.Rotation) > MathHelper.Pi;
            bool rightLegBackwards = Math.Abs(rightLeg.body.Rotation - refLimb.body.Rotation) > MathHelper.Pi;
            float footMoveForce = animParams.ClimbFootMoveForce;
            if (slide) {
                if (!leftLegBackwards) {
                    anim.MoveLimb(leftFoot, new Vector2(footPos.X - ladderSimSize.X * 0.5f, footPos.Y + ladderSimPos.Y), footMoveForce, pullFromCenter: true);
                }
                if (!rightLegBackwards) {
                    anim.MoveLimb(rightFoot, new Vector2(footPos.X, footPos.Y + ladderSimPos.Y), footMoveForce, pullFromCenter: true);
                }
            } else {
                float leftFootPos = MathUtils.Round(footPos.Y + stepHeight, stepHeight * 2f) - stepHeight;
                float prevLeftFootPos = MathUtils.Round(anim.prevFootPos + stepHeight, stepHeight * 2f) - stepHeight;
                if (!leftLegBackwards) {
                    anim.MoveLimb(leftFoot, new Vector2(footPos.X, leftFootPos + ladderSimPos.Y), footMoveForce, pullFromCenter: true);
                }
                float rightFootPos = MathUtils.Round(footPos.Y, stepHeight * 2f);
                float prevRightFootPos = MathUtils.Round(anim.prevFootPos, stepHeight * 2f);
                if (!rightLegBackwards) {
                    anim.MoveLimb(rightFoot, new Vector2(footPos.X, rightFootPos + ladderSimPos.Y), footMoveForce, pullFromCenter: true);
                }
#if CLIENT
                if (Math.Abs(leftFootPos - prevLeftFootPos) > stepHeight && leftFoot.LastImpactSoundTime < Timing.TotalTime - 0.4f) {
                    SoundPlayer.PlaySound("footstep_armor_heavy", leftFoot.WorldPosition, hullGuess: anim.currentHull);
                    leftFoot.LastImpactSoundTime = (float)Timing.TotalTime;
                }
                if (Math.Abs(rightFootPos - prevRightFootPos) > stepHeight && rightFoot.LastImpactSoundTime < Timing.TotalTime - 0.4f) {
                    SoundPlayer.PlaySound("footstep_armor_heavy", rightFoot.WorldPosition, hullGuess: anim.currentHull);
                    rightFoot.LastImpactSoundTime = (float)Timing.TotalTime;
                }
#endif
                anim.prevFootPos = footPos.Y;
            }
            if (!leftLegBackwards) {
                leftLeg.body.ApplyTorque(anim.Dir * -8f);
            }
            if (!rightLegBackwards) {
                rightLeg.body.ApplyTorque(anim.Dir * -8f);
            }
        }
        float movementFactor = handPos.Y / stepHeight * MathHelper.Pi;
        movementFactor = 0.8f + Math.Abs(MathF.Sin(movementFactor));
        Vector2 subSpeed = anim.currentHull != null || ladder.Item.Submarine == null ? Vector2.Zero : ladder.Item.Submarine.Velocity;
        Vector2 climbForce = new Vector2(0f, anim.movement.Y) * movementFactor;
        if (!anim.InWater) {
            climbForce.Y += 0.3f * movementFactor;
        }
        if (character.SimPosition.Y > ladderSimPos.Y) {
            climbForce.Y = Math.Min(0f, climbForce.Y);
        }
        float minHeightFromFloor = anim.ColliderHeightFromFloor / 2f + anim.Collider.Height;
        if (anim.floorFixture != null && !anim.floorFixture.CollisionCategories.HasFlag(FarseerPhysics.Dynamics.Category.Cat4) && !anim.floorFixture.CollisionCategories.HasFlag(FarseerPhysics.Dynamics.Category.Cat3) && character.SimPosition.Y < anim.standOnFloorY + minHeightFromFloor) {
            climbForce.Y = MathHelper.Clamp((anim.standOnFloorY + minHeightFromFloor - character.SimPosition.Y) * 5f, climbForce.Y, 1f);
        }
        anim.Collider.ApplyForce((climbForce * 20f + subSpeed * 50f) * anim.Collider.Mass);
        if (!ladder.Item.Prefab.Triggers.Any()) {
            character.ReleaseSecondaryItem();
            return;
        }
        Rectangle trigger = ladder.Item.Prefab.Triggers.FirstOrDefault();
        trigger = ladder.Item.TransformTrigger(trigger);
        bool isRemote = false;
        bool isClimbing = true;
        if (GameMain.NetworkMember != null && GameMain.NetworkMember.IsClient) {
            isRemote = character.IsRemotelyControlled;
        }
        if (!isRemote && (character.IsKeyDown(InputType.Left) || character.IsKeyDown(InputType.Right)) && !character.IsKeyDown(InputType.Up) && !character.IsKeyDown(InputType.Down)) {
            isClimbing = false;
        }
        if (!isClimbing) {
            character.StopClimbing();
            anim.IgnorePlatforms = false;
        }

        Limb? GetClimbingLimb(LimbType limbType) {
            if (anim.HasMultipleLimbsOfSameType) {
                return anim.GetLimb(limbType, excludeSevered: true, excludeLimbsWithSecondaryType: false, useSecondaryType: true) ?? anim.GetLimb(limbType, excludeSevered: true, excludeLimbsWithSecondaryType: true);
            }
            return anim.GetLimb(limbType);
        }
    }
}

internal static class RaptorSwim {
    //todo consts
    private static float CyclesPerSecond => 0.1f;
    private static (float Min, float Max) RangeAt(int depth) => depth switch {
        0 => (-1f,   0.0f),
        1 => (-0.5f, 0.5f),
        2 => (-0.2f, 0.2f),
        _ => (-0.8f, 0.5f)
    };
    private static float LagAt(int depth) {
        return depth switch {
            0 => 0.0f,
            1 => MathHelper.PiOver4 * 1f,
            2 => MathHelper.PiOver4 * 2f,
            _ => MathHelper.PiOver4 * 3f
        };
    }
    private static float TorqueAt(int depth) {
        return depth switch {
            0 => 7f,
            1 => 5f,
            2 => 3f,
            _ => 1f
        };
    }

    internal static bool Applies(FishAnimController animator) =>
        YAMJConfig.AnimOverrideEnabled &&
        YAMJ.IsPlayerRaptor(animator.Character) &&
        animator.InWater &&
        !animator.IsClimbing &&
        !animator.Character.IsIncapacitated;
        
    private const string KickPhaseKey = "SwimKickPhase";

    internal static void Update(FishAnimController animator, float deltaTime) {
        float moveSpeed = MathF.Pow(animator.movement.Length(), 1.5f);
        
        float phase = animator.GetExtraField<float>(KickPhaseKey); //0f if doesn't exist yet
        phase = MathUtils.WrapAngleTwoPi(phase + deltaTime * CyclesPerSecond * MathHelper.TwoPi * moveSpeed);
        animator.SetExtraField(KickPhaseKey, phase);

        //DriveThigh(animator, LimbType.LeftThigh, phase, moveSpeed);
        //DriveThigh(animator, LimbType.RightThigh, phase + MathHelper.Pi, moveSpeed);
        
        DriveLeg(animator, LimbType.LeftThigh, phase, moveSpeed);
        DriveLeg(animator, LimbType.RightThigh, phase + MathHelper.Pi, moveSpeed);
    }

    private static void DriveLeg(FishAnimController animator, LimbType thighType, float phase, float force) {
        Limb? thigh = animator.GetLimb(thighType);
        if (thigh is null) { return; }
        LimbJoint? thisJoint = animator.LimbJoints.FirstOrDefault(joint => joint.LimbB == thigh);

        int depth = 0;
        while (thisJoint is not null && !thisJoint.IsSevered) {
            float middle = (thisJoint.LowerLimit + thisJoint.UpperLimit) * 0.5f;
            float halfDiff = (thisJoint.UpperLimit - thisJoint.LowerLimit) * 0.5f;
            if (thisJoint.LimitEnabled && halfDiff > 0f) {
                (float min, float max) = RangeAt(depth);
                float blend = (MathF.Sin(phase - LagAt(depth)) + 1f) * 0.5f;
                float target = middle + halfDiff * MathHelper.Lerp(min, max, blend) * animator.Dir;
                Limb childLimb = thisJoint.LimbB;
                childLimb.body.SmoothRotate(childLimb.body.Rotation + (target - thisJoint.JointAngle), TorqueAt(depth) * force, wrapAngle: false);
            }

            LimbJoint? nextJoint = animator.LimbJoints.FirstOrDefault(joint =>
                joint.LimbA == thisJoint.LimbB && !joint.IsSevered
            );
            thisJoint = nextJoint;
            depth++;
        }
    }
}

//replaces vanilla ladder climbing for player raptors with a copy that holds the body upright
[HarmonyPatch(typeof(AnimController), nameof(AnimController.UpdateClimbing))]
internal static class RaptorClimbReplace {
    private static bool Prefix(AnimController __instance) {
        if (!YAMJConfig.AnimOverrideEnabled || __instance is not FishAnimController fish || !YAMJ.IsPlayerRaptor(fish.Character)) { return true; }
        RaptorClimb.Update(fish);
        return false;
    }
}

//vanilla tests ladder reach along the collider's spritesheet axis, which points sideways once the climbing collider is upright; retest it vertically
[HarmonyPatch]
internal static class RaptorClimbLadderReach {
    private static MethodBase TargetMethod() =>
        AccessTools.Method(typeof(Character), nameof(Character.CanInteractWith), new[] { typeof(Item), typeof(float).MakeByRefType(), typeof(bool), typeof(bool) }) ??
        throw new Exception("Character.CanInteractWith(Item, out float, bool, bool) not found");

    private static void Postfix(Character __instance, Item item, ref float distanceToItem, ref bool __result) {
        if (__result || item != __instance.SelectedSecondaryItem || item.GetComponent<Ladder>() is null) { return; }
        if (!RaptorClimb.Applies(__instance.AnimController) || !__instance.CanInteract || !item.IsInteractable(__instance)) { return; }
        Vector2 position = __instance.WorldPosition;
        if (item.IsInsideTrigger(position + new Vector2(0f, 20f)) || item.IsInsideTrigger(position - new Vector2(0f, 60f))) {
            distanceToItem = 0f;
            __result = true;
        }
    }
}

//keeps the collider upright and centered on the ladder while climbing
[HarmonyPatch(typeof(FishAnimController), nameof(FishAnimController.UpdateAnim))]
internal static class RaptorClimbCollider {
    private static void Postfix(FishAnimController __instance) {
        if (RaptorClimb.Applies(__instance)) { RaptorClimb.HoldOnLadder(__instance); }
    }
}

internal static class RaptorSitPose {
    internal static readonly float TorsoTilt = MathHelper.ToRadians(30); // pos = up
    internal static readonly float HeadTilt = MathHelper.ToRadians(-45); // pos = up
    internal const float TorsoDrop = 0.50f;  // sim units (~100 px ea.) torso height target drop
    internal const float BackShift = 0.50f;  // sim units (~100 px ea.) torso pushed back
    internal const float HeadLift = 0.00f;  // sim units (~100 px ea.) head height target boost

    //strength while sitting, starting from the Walk animation's values
    internal const float TorsoTorque = 5f;     // rotating the torso to its angle
    internal const float HeadTorque = 6f;      // rotating the head to its angle
    internal const float TorsoMoveForce = 5f;   // extra push of the torso towards its target
    internal const float HeadMoveForce = 2f;    // extra push of the head towards its target
    internal const float TorsoPullForce = 20f; // torso pull joint cap per kg; this is what mostly holds it in place
    internal const float HeadPullForce = 5f;  // head pull joint cap per kg
    private const float DefaultPullForce = 1000f; // vanilla cap per kg, restored when the raptor stops sitting
    
    //controllers whose pull joint caps were changed and still need restoring
    private static readonly ConditionalWeakTable<FishAnimController, object> changedPull = new();

    //called every walk update
    internal static void UpdatePullForces(FishAnimController anim, bool sitting) {
        Limb? torso = anim.GetLimb(LimbType.Torso);
        Limb? head = anim.GetLimb(LimbType.Head);
        if (sitting) {
            if (torso is not null) { torso.PullJointMaxForce = TorsoPullForce * torso.Mass; }
            if (head is not null) { head.PullJointMaxForce = HeadPullForce * head.Mass; }
            changedPull.AddOrUpdate(anim, anim);
        } else if (changedPull.TryGetValue(anim, out _)) {
            if (torso is not null) { torso.PullJointMaxForce = DefaultPullForce * torso.Mass; }
            if (head is not null) { head.PullJointMaxForce = DefaultPullForce * head.Mass; }
            changedPull.Remove(anim);
        }
    }

    internal static bool IsCrouchHeld(Character character) {
        #if CLIENT
            // other players' raptors in multiplayer: use what the server relayed
            if (GameMain.Client != null && character != Character.Controlled) {
                return remoteCrouching.Contains(character.ID);
            }
        #endif
        return character.IsKeyDown(InputType.Crouch);
    }   

    internal static bool Applies(AnimController? anim) {
        if (anim is not FishAnimController fish || !RaptorGait.Applies(fish)) { return false; }
        if (!fish.OnGround || Math.Abs(fish.TargetMovement.X) > 0.01f) { return false; }
        if (fish.Character.IsIncapacitated) { return false; }
        return IsCrouchHeld(fish.Character);
    }
    
    private const double ResendInterval = 2.0; //seconds

#if CLIENT
    private static readonly HashSet<ushort> remoteCrouching = new();

    // Called from Plugin.InitProjectSpecific, i.e. during Init(), before content load.
    internal static void InitializeNetworking() {
        remoteCrouching.Clear();
        Networking.RegisterHeaders();
        Networking.RegisterHandler<RaptorCrouchMessage>(OnCrouchReceived);
    }

    private static void OnCrouchReceived(RaptorCrouchMessage state) {
        if (state.Held) {
            remoteCrouching.Add(state.CharacterId);
        } else {
            remoteCrouching.Remove(state.CharacterId);
        }
    }
#endif

#if SERVER
    private readonly record struct SentState(bool Held, double Time);
    private static readonly Dictionary<ushort, SentState> lastSent = new();

    internal static void InitializeNetworking() {
        lastSent.Clear();
        Networking.RegisterHeaders();
    }

    //called every animation update for every creature
    internal static void ServerUpdate(Character character) {
        if (GameMain.Server is null) { return; }
        if (!YAMJ.IsPlayerRaptor(character)) { return; }

        bool held = YAMJConfig.AnimOverrideEnabled && !character.IsIncapacitated && character.IsKeyDown(InputType.Crouch);
        double currentTime = Timing.TotalTime;
        if (lastSent.TryGetValue(character.ID, out SentState sent)) {
            bool changed = sent.Held != held;
            bool shouldResend = held && currentTime - sent.Time >= ResendInterval;
            if (!changed && !shouldResend) { return; }
        } else if (!held) {
            return; // never sent & not held
        }

        lastSent[character.ID] = new SentState(held, currentTime);
        Networking.Broadcast(new RaptorCrouchMessage { CharacterId = character.ID, Held = held });
    }
#endif
}

//makes the legs go limp while sitting
[HarmonyPatch(typeof(Limb), nameof(Limb.MoveToPos))]
internal static class RaptorPose_Legs {
    private static bool Prefix(Limb __instance) {
        //vanilla controller only moves the feet
        if (__instance.type is not (LimbType.LeftFoot or LimbType.RightFoot)) { return true; }
        return !RaptorSitPose.Applies(__instance.ragdoll as AnimController);
    }
}

//torque and move force overrides for sitting pose
[HarmonyPatch]
internal static class RaptorPose_SitForces {
    private static IEnumerable<MethodBase> TargetMethods() {
        yield return AccessTools.PropertyGetter(typeof(FishAnimController), nameof(FishAnimController.TorsoTorque));
        yield return AccessTools.PropertyGetter(typeof(FishAnimController), nameof(FishAnimController.HeadTorque));
        yield return AccessTools.PropertyGetter(typeof(FishAnimController), nameof(FishAnimController.TorsoMoveForce));
        yield return AccessTools.PropertyGetter(typeof(FishAnimController), nameof(FishAnimController.HeadMoveForce));
    }

    private static void Postfix(FishAnimController __instance, MethodBase __originalMethod, ref float __result) {
        if (!RaptorSitPose.Applies(__instance)) { return; }
        switch (__originalMethod.Name) {
            case "get_" + nameof(FishAnimController.TorsoTorque): __result = RaptorSitPose.TorsoTorque; break;
            case "get_" + nameof(FishAnimController.HeadTorque): __result = RaptorSitPose.HeadTorque; break;
            case "get_" + nameof(FishAnimController.TorsoMoveForce): __result = RaptorSitPose.TorsoMoveForce; break;
            case "get_" + nameof(FishAnimController.HeadMoveForce): __result = RaptorSitPose.HeadMoveForce; break;
        }
    }
}

//torso angle edit for sitting pose
[HarmonyPatch(typeof(AnimController), nameof(AnimController.TorsoAngle), MethodType.Getter)]
internal static class RaptorPose_Torso {
    private static void Postfix(AnimController __instance, ref float? __result) {
        if (__result.HasValue && RaptorSitPose.Applies(__instance)) { __result += RaptorSitPose.TorsoTilt; }
    }
}

//torso height edit for sitting pose
[HarmonyPatch(typeof(AnimController), nameof(AnimController.TorsoPosition), MethodType.Getter)]
internal static class RaptorPose_TorsoPos {
    private static void Postfix(AnimController __instance, ref float? __result) {
        if (__result.HasValue && RaptorSitPose.Applies(__instance)) { __result -= RaptorSitPose.TorsoDrop; }
    }
}

//head angle edit for sitting pose
[HarmonyPatch(typeof(AnimController), nameof(AnimController.HeadAngle), MethodType.Getter)]
internal static class RaptorPose_HeadAngle {
    private static void Postfix(AnimController __instance, ref float? __result) {
        if (__result.HasValue && RaptorSitPose.Applies(__instance)) { __result += RaptorSitPose.HeadTilt; }
    }
}

//head height edit for sitting pose
[HarmonyPatch(typeof(AnimController), nameof(AnimController.HeadPosition), MethodType.Getter)]
internal static class RaptorPose_HeadPos {
    private static void Postfix(AnimController __instance, ref float? __result) {
        if (__result.HasValue && RaptorSitPose.Applies(__instance)) { __result += RaptorSitPose.HeadLift; }
    }
}

//changes how the feet targets are positioned during walk anim
[HarmonyPatch(typeof(Limb), nameof(Limb.StepOffset), MethodType.Getter)]
internal static class LimbStepOffsetGet {
    private static void Postfix(Limb __instance, ref Vector2 __result) {
        if (__instance.type is not (LimbType.LeftFoot or LimbType.RightFoot)) { return; }
        if (__instance.ragdoll is not FishAnimController anim || !RaptorGait.Applies(anim)) { return; }
        __result.X += RaptorGait.ExtraStepOffset(anim, __instance.type == LimbType.LeftFoot);
    }
}

//apply extra force/torque to legs during walk anim; pushes torso back for sit pose
[HarmonyPatch(typeof(FishAnimController), nameof(FishAnimController.UpdateWalkAnim))]
internal static class FishControllerUpdateWalkAnim {
    private static void Postfix(FishAnimController __instance) {
        if (!RaptorGait.Applies(__instance)) { return; }
        if (__instance.SimplePhysicsEnabled) { return; }
        bool sitting = RaptorSitPose.Applies(__instance);
        RaptorSitPose.UpdatePullForces(__instance, sitting);
        if (sitting) {
            if (__instance.GetLimb(LimbType.Torso) is { } torso) {
                torso.PullJointWorldAnchorB -= new Vector2(RaptorSitPose.BackShift * __instance.Dir, 0f);
            }
            return;
        }
        RaptorGait.Gait gait = RaptorGait.Current(__instance);
        RaptorGait.DriveLeg(__instance, gait, LimbType.LeftThigh, LimbType.LeftLeg, leftFoot: true);
        RaptorGait.DriveLeg(__instance, gait, LimbType.RightThigh, LimbType.RightLeg, leftFoot: false);
    }
}

//changes swim animation to kick legs
[HarmonyPatch(typeof(FishAnimController), nameof(FishAnimController.UpdateSineAnim))]
internal static class RaptorSwimKickPatch {
    private static void Postfix(FishAnimController __instance, float deltaTime) {
        if (RaptorSwim.Applies(__instance)) {
            RaptorSwim.Update(__instance, deltaTime);
        }
    }
}

#if SERVER
//send pRaptors crouch key status to clients
[HarmonyPatch(typeof(FishAnimController), nameof(FishAnimController.UpdateAnim))]
internal static class RaptorSitNet_ServerUpdate {
    private static void Postfix(FishAnimController __instance) {
        RaptorSitPose.ServerUpdate(__instance.Character);
    }
}
#endif