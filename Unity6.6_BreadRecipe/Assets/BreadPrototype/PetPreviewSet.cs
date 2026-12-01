using UnityEngine;

namespace BreadPrototype
{
    // The rigged pet models shown breathing in the bag (가방): one entry per pet kind, in PetKinds order.
    // Lives in Resources/PetPreviewSet.asset so the notebook can load it without a scene reference.
    [CreateAssetMenu(menuName = "Bread Prototype/Pet Preview Set")]
    public sealed class PetPreviewSet : ScriptableObject
    {
        public GameObject[] models;                       // rigged FBX (has the Idle animation)
        public RuntimeAnimatorController[] controllers;   // default state Idle
        public Material[] materials;                      // the pet's own material (the rigged FBX's is a stand-in)
    }
}
