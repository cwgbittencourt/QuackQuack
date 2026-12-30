using System.Collections;
using QuackQuack.Core.Shared;
using QuackQuack.Presentation.UI;
using QuackQuack.Presentation.Weapons;
using QuackQuack.Systems.Run;
using UnityEngine;

namespace QuackQuack.Gameplay.Player
{
    // Serialized composition keeps Presentation independent of actors and run services.
    public sealed class GameplayHudComposition : MonoBehaviour
    {
        [SerializeField] private GameplayHud hud;
        [SerializeField] private ContextualHintsView hints;
        [SerializeField] private SpecialEnemyBarsView specials;
        [SerializeField] private RectTransform specialArea;
        [SerializeField] private PlayerController player;
        [SerializeField] private RunDirector director;
        [SerializeField] private Camera worldCamera;
        private SpecialEnemyRegistry empty;
        private bool ready;
        private PrimaryAimIndicator aim;
        public bool Ready => ready;
        private IEnumerator Start()
        {
            while (GameBootstrap.Instance == null || player == null || player.State == null || (director != null && !director.Ready)) yield return null;
            ready = true;
            if (isActiveAndEnabled) Bind();
        }
        private void Bind()
        {
            if(aim==null&&player.Definition.PrimaryAttackPolicy!=null)
            {
                var root=new GameObject("Primary aim indicator");root.transform.SetParent(player.transform,false);
                aim=root.AddComponent<PrimaryAimIndicator>();
                var actor=player.GetComponentInChildren<CartoonActorVisual>();
                var image=actor!=null?actor.GetComponent<SpriteRenderer>():null;
                float radius=image!=null?Mathf.Max(image.bounds.extents.x,image.bounds.extents.y)+.12f:.9f;
                aim.Initialize(radius);
            }
            hud.Bind(player.Snapshot);
            player.QuackRecoveryDenied-=hud.FlashBreathRecoveryDenied;
            player.QuackRecoveryDenied+=hud.FlashBreathRecoveryDenied;
            hints.Bind(GameBootstrap.Instance.Run, () => player.HintInputSource);
            if (director == null && empty == null) empty = new SpecialEnemyRegistry(1);
            specials.Bind(director != null ? director.SpecialEnemies : empty, worldCamera, specialArea);
        }
        private void OnEnable() { if (ready && GameBootstrap.Instance != null) Bind(); }
        private void LateUpdate()
        {
            if(!ready||aim==null||player==null||GameBootstrap.Instance==null)return;
            aim.Render(player.transform.position,player.QuackFacing,
                player.isActiveAndEnabled&&player.State.Health>0&&!GameBootstrap.Instance.Run.Outcome.HasValue);
        }
        private void OnDisable()
        {
            if(aim!=null)aim.SetVisible(false);
            if(player!=null&&hud!=null)player.QuackRecoveryDenied-=hud.FlashBreathRecoveryDenied;
            if (hud != null) hud.Unbind();
            if (hints != null) hints.Unbind();
            if (specials != null) specials.Unbind();
        }
    }
}
