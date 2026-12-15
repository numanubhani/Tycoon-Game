using BusinessEmpire.Upgrades;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Tools > Greybox > Setup Upgrades (also part of Build M2):
    /// adds the UpgradeManager to GameSystems and the main-screen Upgrades button (UI_Upgrades).
    /// Safe to run again.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class UpgradesBuilder
    {
        [MenuItem("Tools/Greybox/Setup Upgrades")]
        public static void SetupFromMenu()
        {
            SetupInActiveScene();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void SetupInActiveScene()
        {
            var systems = GameObject.Find("GameSystems") ?? new GameObject("GameSystems");
            if (systems.GetComponent<UpgradeManager>() == null) systems.AddComponent<UpgradeManager>();
            if (Object.FindAnyObjectByType<UpgradesHUD>(FindObjectsInactive.Include) == null)
                new GameObject("UI_Upgrades", typeof(RectTransform), typeof(UpgradesHUD));
            EditorSceneManager.MarkSceneDirty(systems.scene);
            Debug.Log("[Upgrades] UpgradeManager and the Upgrades button are set up.");
        }
    }
}
