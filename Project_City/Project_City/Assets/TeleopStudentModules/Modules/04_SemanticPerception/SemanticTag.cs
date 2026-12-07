using UnityEngine;

namespace TeleopStudentModules
{
    // STUDENT 4 — Semantic categories used by the whole semantic module.
   public enum SemanticCategory { Unknown, Road, Building, StaticObject, Vehicle, Pedestrian, EgoVehicle, Sidewalk }

    // STUDENT 4 — Stores the semantic category of one scene object.
    // Added automatically by SemanticAutoLabeler (you never add it by hand).
    public sealed class SemanticTag : MonoBehaviour
    {
        public SemanticCategory category = SemanticCategory.Unknown;
        public bool isDynamic;   // true = moving object (car driving, pedestrian walking)
    }
}
