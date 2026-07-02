using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HoopsFPS.EditorTools
{
    /// <summary>
    /// Editor utilities:
    /// - Create the GameConfig asset (inspector tuning + persistence).
    /// - Build a bot Animator from imported Mixamo clips, so dropping in a
    ///   character upgrades the bots with zero code changes.
    /// </summary>
    public static class HoopsFpsTools
    {
        [MenuItem("HoopsFPS/Create Config Asset")]
        public static void CreateConfig()
        {
            const string dir = "Assets/HoopsFPS/Resources";
            const string path = dir + "/GameConfig.asset";
            if (AssetDatabase.LoadAssetAtPath<GameConfig>(path) != null)
            {
                EditorUtility.DisplayDialog("HoopsFPS", "GameConfig.asset already exists.", "OK");
                return;
            }
            if (!AssetDatabase.IsValidFolder(dir))
                AssetDatabase.CreateFolder("Assets/HoopsFPS", "Resources");
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            AssetDatabase.CreateAsset(cfg, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = cfg;
            Debug.Log("HoopsFPS: created " + path);
        }

        /// <summary>
        /// Expects clips imported (e.g. from Mixamo, 'in place' export) and
        /// named/containing: Idle, Jog (or Run), Call (or Wave/RaiseHand),
        /// Hold, Shoot (or Throw), Catch. Builds Animator + states + a Speed
        /// blend between Idle and Jog, saves it next to the clips, and tells
        /// you where to put the character prefab.
        /// </summary>
        [MenuItem("HoopsFPS/Build Bot Animator From Selected Clips")]
        public static void BuildAnimator()
        {
            const string path = "Assets/HoopsFPS/Resources/HoopsFPS/BotAnimator.controller";
            if (!AssetDatabase.IsValidFolder("Assets/HoopsFPS/Resources"))
                AssetDatabase.CreateFolder("Assets/HoopsFPS", "Resources");
            if (!AssetDatabase.IsValidFolder("Assets/HoopsFPS/Resources/HoopsFPS"))
                AssetDatabase.CreateFolder("Assets/HoopsFPS/Resources", "HoopsFPS");

            var clips = new System.Collections.Generic.Dictionary<string, AnimationClip>();
            foreach (var obj in Selection.objects)
            {
                string assetPath = AssetDatabase.GetAssetPath(obj);
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                {
                    if (sub is AnimationClip clip && !clip.name.StartsWith("__preview"))
                        clips[clip.name.ToLowerInvariant()] = clip;
                }
            }
            if (clips.Count == 0)
            {
                EditorUtility.DisplayDialog("HoopsFPS",
                    "Select the imported animation FBX files first (Project window), then run this.",
                    "OK");
                return;
            }

            AnimationClip Find(params string[] keys)
            {
                foreach (var k in keys)
                    foreach (var kv in clips)
                        if (kv.Key.Contains(k)) return kv.Value;
                return null;
            }

            var idle = Find("idle");
            var jog = Find("jog", "run", "walk");
            var call = Find("call", "wave", "raise");
            var hold = Find("hold", "dribble");
            var shoot = Find("shoot", "throw", "jump shot");
            var katch = Find("catch", "receive");

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Call", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Hold", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Catch", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            var locomotion = sm.AddState("Locomotion");
            var tree = new BlendTree { name = "Locomotion", blendParameter = "Speed" };
            AssetDatabase.AddObjectToAsset(tree, ctrl);
            if (idle != null) tree.AddChild(idle, 0f);
            if (jog != null) tree.AddChild(jog, GameConfig.I.bot.jogSpeed);
            locomotion.motion = tree;
            sm.defaultState = locomotion;

            void BoolState(string name, AnimationClip clip, string param)
            {
                if (clip == null) return;
                var st = sm.AddState(name);
                st.motion = clip;
                var to = locomotion.AddTransition(st);
                to.AddCondition(AnimatorConditionMode.If, 0f, param);
                to.hasExitTime = false;
                to.duration = 0.15f;
                var back = st.AddTransition(locomotion);
                back.AddCondition(AnimatorConditionMode.IfNot, 0f, param);
                back.hasExitTime = false;
                back.duration = 0.15f;
            }

            void TriggerState(string name, AnimationClip clip, string param)
            {
                if (clip == null) return;
                var st = sm.AddState(name);
                st.motion = clip;
                var to = locomotion.AddTransition(st);
                to.AddCondition(AnimatorConditionMode.If, 0f, param);
                to.hasExitTime = false;
                to.duration = 0.08f;
                var back = st.AddTransition(locomotion);
                back.hasExitTime = true;
                back.exitTime = 0.95f;
                back.duration = 0.15f;
            }

            BoolState("Call", call, "Call");
            BoolState("Hold", hold, "Hold");
            TriggerState("Shoot", shoot, "Shoot");
            TriggerState("Catch", katch, "Catch");

            AssetDatabase.SaveAssets();
            Debug.Log("HoopsFPS: built " + path + "\nNow: 1) drag your character model into a scene, " +
                "2) add an Animator using this controller, 3) save it as a prefab at " +
                "Assets/HoopsFPS/Resources/HoopsFPS/BotCharacter.prefab — the bots pick it up automatically.");
        }
    }
}
