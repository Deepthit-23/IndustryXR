using UnityEngine;

namespace TwinSight
{
    [CreateAssetMenu(menuName = "TwinSight/Sheet Material Profile")]
    public sealed class SheetMaterialProfile : ScriptableObject
    {
        public string materialId = "mild-steel";
        public string displayName = "Mild steel";
        public float thicknessMm = 1.5f;
        [Range(0, 1)] public float recommendedGripMin = .35f;
        [Range(0, 1)] public float recommendedGripMax = .6f;
        public float recommendedRpmMin = 25f;
        public float recommendedRpmMax = 55f;
        public float maximumRpm = 70f;
        public float feedScale = 1f;
        public Color sheetColor = new Color(.47f, .62f, .7f);
        [TextArea] public string notes;
    }
}
