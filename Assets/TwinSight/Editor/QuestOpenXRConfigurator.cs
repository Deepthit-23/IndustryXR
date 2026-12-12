using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace TwinSight.Editor
{
    [InitializeOnLoad]
    public static class QuestOpenXRConfigurator
    {
        const string Stamp = "TwinSight.QuestOpenXR.v3";

        static QuestOpenXRConfigurator()
        {
            EditorApplication.delayCall += ConfigureOnce;
        }

        [MenuItem("TwinSight/Configure Quest OpenXR")]
        public static void Configure()
        {
            var perBuildTarget = GetOrCreateSettings();
            if (!perBuildTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
                perBuildTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);

            XRGeneralSettings general = perBuildTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            general.InitManagerOnStart = true;
            bool loaderAssigned = XRPackageMetadataStore.AssignLoader(
                general.AssignedSettings,
                "UnityEngine.XR.OpenXR.OpenXRLoader",
                BuildTargetGroup.Android);

            OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (!settings)
            {
                Debug.LogWarning("TwinSight: OpenXR loader was assigned, but Android OpenXR feature assets are still importing. Run TwinSight > Configure Quest OpenXR once more after compilation.");
                return;
            }

            var features = settings.GetFeatures();
            // Features load as null while their package (for example, the Meta XR SDK) is missing.
            // Saving in that state would erase their references from the settings asset.
            if (Array.Exists(features, feature => !feature))
            {
                Debug.LogWarning("TwinSight: some Android OpenXR features are not loaded, so nothing was changed. Check that the Meta XR Core SDK is installed, restart Unity, then run TwinSight > Configure Quest OpenXR.");
                return;
            }
            bool hasMetaQuestSupport = Array.Exists(features, feature =>
                (feature.GetType().FullName ?? feature.GetType().Name).Contains("MetaQuestFeature"));
            // Meta's and Unity's hand tracking data sources both add to the hand tracker create chain,
            // and OpenXR validation fails the build when both are on. Keep Meta's when it is installed.
            bool hasMetaHandDataSource = Array.Exists(features, feature =>
                feature.GetType().Name == "MetaHandTrackingDataSourceFeature");
            int enabled = 0;
            int disabled = 0;
            foreach (var feature in features)
            {
                string type = feature.GetType().FullName ?? feature.GetType().Name;
                bool conflictingHandDataSource = hasMetaHandDataSource &&
                                                 feature.GetType().Name == "HandTrackingDataSourceFeature";
                if ((hasMetaQuestSupport && type.Contains("OculusQuestFeature")) || conflictingHandDataSource)
                {
                    if (feature.enabled)
                    {
                        feature.enabled = false;
                        EditorUtility.SetDirty(feature);
                        disabled++;
                    }
                    continue;
                }
                bool required = type.Contains("HandTracking") ||
                                type.Contains("OculusTouchControllerProfile") ||
                                type.Contains("MetaQuestFeature") ||
                                (!hasMetaQuestSupport && type.Contains("OculusQuestFeature"));
                if (!required || feature.enabled) continue;
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
                enabled++;
            }
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(general.AssignedSettings);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            SessionState.SetBool(Stamp, true);
            Debug.Log("TwinSight Quest OpenXR configured. Loader assigned: " + loaderAssigned + "; features enabled: " + enabled + "; conflicting legacy features disabled: " + disabled + ". Check Project Validation before building.");
        }

        static void ConfigureOnce()
        {
            if (SessionState.GetBool(Stamp, false) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try { Configure(); }
            catch (Exception exception) { Debug.LogWarning("TwinSight could not finish automatic Quest OpenXR setup: " + exception.Message + ". Use TwinSight > Configure Quest OpenXR."); }
        }

        static XRGeneralSettingsPerBuildTarget GetOrCreateSettings()
        {
            MethodInfo method = typeof(XRGeneralSettingsPerBuildTarget).GetMethod("GetOrCreate", BindingFlags.Static | BindingFlags.NonPublic);
            if (method == null) throw new MissingMethodException("XRGeneralSettingsPerBuildTarget.GetOrCreate");
            return (XRGeneralSettingsPerBuildTarget)method.Invoke(null, null);
        }
    }
}
