using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    /// <summary>Authors editable clips/controllers once. Runtime only drives Animator parameters.</summary>
    public static class SpriteAnimatorTools
    {
        public static void Configure(GameObject root, SpriteRenderer renderer, string assetName,
            Sprite[] idle, Sprite[] move, Sprite[] attack, Sprite[] death,
            float idleFrameSeconds, float moveFrameSeconds, float attackSeconds, float deathFrameSeconds, bool facesLeft)
        {
            string bindingPath = AnimationUtility.CalculateTransformPath(renderer.transform, root.transform);
            var idleClip = Clip(assetName + "_Idle", bindingPath, idle, idle.Length * idleFrameSeconds, true);
            var moveClip = move.Length > 0 ? Clip(assetName + "_Move", bindingPath, move, move.Length * moveFrameSeconds, true) : null;
            var attackClip = Clip(assetName + "_Attack", bindingPath, attack, attackSeconds, false);
            var deathClip = death.Length > 0 ? Clip(assetName + "_Death", bindingPath, death, death.Length * deathFrameSeconds, false) : null;
            string controllerPath = "Assets/Settings/" + assetName + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (!controller)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
                controller.AddParameter(new AnimatorControllerParameter { name = "Alive", type = AnimatorControllerParameterType.Bool, defaultBool = true });
                controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
                controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);
                controller.AddParameter(new AnimatorControllerParameter { name = "AttackSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                var graph = controller.layers[0].stateMachine;
                var idleState = graph.AddState("Idle", new Vector3(260, 40));
                idleState.motion = idleClip;
                graph.defaultState = idleState;
                var attackState = graph.AddState("Attack", new Vector3(510, 40));
                attackState.motion = attackClip;
                attackState.speedParameter = "AttackSpeed";
                attackState.speedParameterActive = true;
                var fire = graph.AddAnyStateTransition(attackState);
                Immediate(fire);
                fire.canTransitionToSelf = true;
                fire.AddCondition(AnimatorConditionMode.If, 0, "Alive");
                fire.AddCondition(AnimatorConditionMode.If, 0, "Attack");
                var recover = attackState.AddTransition(idleState);
                Immediate(recover);
                recover.hasExitTime = true;
                recover.exitTime = 1f;
                recover.AddCondition(AnimatorConditionMode.IfNot, 0, "Moving");
                if (moveClip)
                {
                    var moveState = graph.AddState("Move", new Vector3(260, 170));
                    moveState.motion = moveClip;
                    var walk = idleState.AddTransition(moveState);
                    Immediate(walk);
                    walk.AddCondition(AnimatorConditionMode.If, 0, "Moving");
                    var stop = moveState.AddTransition(idleState);
                    Immediate(stop);
                    stop.AddCondition(AnimatorConditionMode.IfNot, 0, "Moving");
                    var resumeWalk = attackState.AddTransition(moveState);
                    Immediate(resumeWalk);
                    resumeWalk.AddCondition(AnimatorConditionMode.If, 0, "Moving");
                }
                if (deathClip)
                {
                    var deathState = graph.AddState("Death", new Vector3(510, 220));
                    deathState.motion = deathClip;
                    var die = graph.AddAnyStateTransition(deathState);
                    Immediate(die);
                    die.canTransitionToSelf = false;
                    die.AddCondition(AnimatorConditionMode.If, 0, "Death");
                }
                foreach (var state in graph.states) state.state.writeDefaultValues = false;
            }
            else
            {
                // Reapplying art preserves user-authored transition graphs and existing asset GUIDs.
                foreach (var state in controller.layers[0].stateMachine.states)
                {
                    switch (state.state.name)
                    {
                        case "Idle": state.state.motion = idleClip; break;
                        case "Move": state.state.motion = moveClip; break;
                        case "Attack": state.state.motion = attackClip; break;
                        case "Death": state.state.motion = deathClip; break;
                    }
                }
            }
            EditorUtility.SetDirty(controller);
            var animator = root.GetComponent<Animator>();
            if (!animator) animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.Normal;
            var adapter = root.GetComponent<CSpriteAnimation>();
            if (!adapter) adapter = root.AddComponent<CSpriteAnimation>();
            var fields = new SerializedObject(adapter);
            fields.FindProperty("animator").objectReferenceValue = animator;
            fields.FindProperty("spriteRenderer").objectReferenceValue = renderer;
            fields.FindProperty("attackClip").objectReferenceValue = attackClip;
            fields.FindProperty("deathClip").objectReferenceValue = deathClip;
            fields.FindProperty("artworkFacesLeft").boolValue = facesLeft;
            fields.FindProperty("attackImpactFraction").floatValue = 0.5f;
            fields.FindProperty("corpseHoldSeconds").floatValue = 0.25f;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Immediate(AnimatorStateTransition transition)
        {
            transition.duration = 0;
            transition.hasFixedDuration = true;
            transition.hasExitTime = false;
        }

        private static AnimationClip Clip(string name, string path, Sprite[] frames, float seconds, bool loop)
        {
            if (frames.Length == 0) throw new InvalidOperationException(name + ": empty animation frames.");
            string assetPath = "Assets/Settings/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (!clip)
            {
                clip = new AnimationClip { name = name };
                AssetDatabase.CreateAsset(clip, assetPath);
            }
            clip.frameRate = 60;
            var keys = new ObjectReferenceKeyframe[frames.Length + 1];
            for (int i = 0; i < frames.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i * seconds / frames.Length, value = frames[i] };
            keys[frames.Length] = new ObjectReferenceKeyframe { time = seconds, value = loop ? frames[0] : frames[frames.Length - 1] };
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve(path, typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
