using UnityEngine;

namespace TwinSight
{
    // Lives in a Resources folder so the materials are available without a scene reference.
    [CreateAssetMenu(menuName = "TwinSight/Sheet Material Catalog")]
    public sealed class SheetMaterialCatalog : ScriptableObject
    {
        public const string ResourceName = "SheetMaterialCatalog";
        public SheetMaterialProfile[] profiles;
    }
}
