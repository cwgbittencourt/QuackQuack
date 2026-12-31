using UnityEngine;

namespace QuackQuack.Content.Enemies
{
    [CreateAssetMenu(menuName="QuackQuack/Spider web visual")]
    public sealed class SpiderWebVisualDefinition : ScriptableObject
    {
        [SerializeField] private float launchRadius=.18f, expansionSeconds=.15f;
        public float LaunchRadius => launchRadius;
        public float ExpansionSeconds => expansionSeconds;
        public bool IsValid => launchRadius>0 && !float.IsInfinity(launchRadius) &&
            expansionSeconds>0 && !float.IsInfinity(expansionSeconds);
        public float RadiusAt(float age,float maximumRadius) =>
            Mathf.Lerp(Mathf.Min(launchRadius,maximumRadius),maximumRadius,Mathf.Clamp01(age/expansionSeconds));
    }
}
