#if UNITY_EDITOR
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

/// <summary>
/// Procedural builder for the player body's animator controller.
/// Scans the project for Human Basic Motions FREE clips (by name pattern),
/// builds Assets/Scripts/Player/PlayerBodyAnimator.controller with a
/// Speed-parameter blend tree (0=idle, 1=walk, 2=run) plus a Jump trigger
/// state, and auto-assigns it to the body model's Animator.
///
/// Menu: Tools > Build Player Animator
/// </summary>
public static class PlayerAnimatorBuilder
{
    [MenuItem("Tools/Build Player Animator")]
    static void Build()
    {
        Debug.Log("<< PLAYER ANIMATOR BUILDER >>");

        // ---- Find clips by pattern anywhere in the project ----
        var clips = AssetDatabase.FindAssets("t:AnimationClip")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.Contains("Basic Motions") || p.Contains("BasicMotions") ||
                        p.Contains("Kevin Iglesias") || p.Contains("Human Animations"))
            .Select(p => (path: p, clip: AssetDatabase.LoadAssetAtPath<AnimationClip>(p)))
            .Where(x => x.clip != null)
            .ToList();

        if (clips.Count == 0)
        {
            Debug.LogError("No 'Basic Motions' clips found in the project. " +
                           "Import the Human Basic Motions FREE pack first.");
            return;
        }

        // Prefer in-place / plain forward clips; skip RootMotion folder and
        // directional variants (Left/Right/Backward) so Find("Walk") grabs
        // Walk01_Forward, not Walk01_BackwardLeft.
        clips.RemoveAll(x => x.path.Contains("[RM]") || x.path.Contains("RootMotion"));

        AnimationClip Pick(string word)
        {
            // "Male" clips preferred over "Female" variants of the same motion
            var fwdMale = clips.Where(x => x.path.Contains(word) &&
                                           x.path.Contains("/Male/") &&
                                           (x.path.EndsWith("_Forward.fbx") ||
                                            x.path.Contains("_Forward.fbx")))
                               .ToList();
            if (fwdMale.Count > 0) return fwdMale[0].clip;

            var fwd = clips.Where(x => x.path.Contains(word) &&
                                       (x.path.EndsWith("_Forward.fbx") ||
                                        x.path.Contains("_Forward.fbx")))
                            .ToList();
            if (fwd.Count > 0) return fwd[0].clip;

            var maleAny = clips.Where(x => x.path.Contains(word) &&
                                           x.path.Contains("/Male/")).ToList();
            if (maleAny.Count > 0) return maleAny[0].clip;

            var any = clips.Where(x => x.path.Contains(word)).ToList();
            return any.Count > 0 ? any[0].clip : null;
        }

        var idle = Pick("Idle01") ?? Pick("Idle") ?? clips[0].clip;
        var walk = Pick("Walk01") ?? Pick("Walk");
        var run  = Pick("Run01")  ?? Pick("Run");
        var jump = Pick("Jump01") ?? Pick("Jump");

        Debug.Log($"Clips found: idle={idle?.name}, walk={walk?.name}, run={run?.name}, jump={jump?.name}");
        if (walk == null || run == null)
        {
            Debug.LogError("Could not find walk and/or run clips by pattern. " +
                           "Listing all found paths for diagnosis:");
            foreach (var c in clips) Debug.Log($"  clip: {c.path}");
            return;
        }

        // ---- Build controller ----
        string outPath = "Assets/Scripts/Player/PlayerBodyAnimator.controller";
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(outPath);
        var layer = ctrl.layers[0];

        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        if (jump != null) ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);

        // Locomotion blend tree
        var blend = new BlendTree();
        AssetDatabase.AddObjectToAsset(blend, ctrl);
        blend.name = "Locomotion";
        blend.blendParameter = "Speed";
        blend.AddChild(idle, 0f);
        blend.AddChild(walk, 1f);
        blend.AddChild(run,  2f);

        var locoState = layer.stateMachine.AddState("Locomotion");
        locoState.motion = blend;

        if (jump != null)
        {
            var jumpState = layer.stateMachine.AddState("Jump");
            jumpState.motion = jump;

            var toJump = locoState.AddTransition(jumpState);
            toJump.hasExitTime = false;
            toJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            var back = jumpState.AddTransition(locoState);
            back.hasExitTime = true;           // play the jump clip once, then return
            back.exitTime = 0.95f;
            back.duration = 0.1f;
        }

        AssetDatabase.SaveAssets();
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.ImportAsset(outPath);
        Debug.Log($"Built {outPath}");

        // ---- Auto-assign to the body model's Animator ----
        var body = Object.FindFirstObjectByType<PlayerBody>();
        Animator target = null;
        if (body != null && body.model != null)
            target = body.model.GetComponentInChildren<Animator>();

        if (target == null)
        {
            // Fall back: any Animator under the Player object
            var player = Object.FindFirstObjectByType<PlayerController>();
            if (player != null) target = player.GetComponentInChildren<Animator>();
        }

        if (target == null)
        {
            Debug.LogWarning("No Animator found on the body model. Assign " +
                             "PlayerBodyAnimator.controller manually once the " +
                             "knight is parented under the Player.");
            return;
        }

        target.runtimeAnimatorController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(outPath);
        EditorUtility.SetDirty(target);
        Debug.Log($"Assigned PlayerBodyAnimator to '{target.name}'. Add the " +
                  "PlayerAnimator component to the Player object (it reads your real " +
                  "movement speed and drives the Speed/Jump parameters).");
    }
}
#endif
