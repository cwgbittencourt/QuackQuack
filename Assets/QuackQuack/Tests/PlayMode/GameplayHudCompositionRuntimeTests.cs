using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using QuackQuack.Core.Run;
using QuackQuack.Gameplay.Player;
using QuackQuack.Gameplay.Weapons;
using QuackQuack.Presentation.UI;
using QuackQuack.Presentation.Weapons;
using QuackQuack.Systems.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace QuackQuack.Tests.PlayMode
{
    [Category("HudCompositionRuntime")]
    public sealed class GameplayHudCompositionRuntimeTests
    {
        private string directory;
        private Func<string> previousPath;
        private RunDirector director;
        private GameplayHudComposition composition;
        private GameplayHud hud;
        private static T Field<T>(Object target, string name) => (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
        private IEnumerator Load(string entry)
        {
            directory = Path.Combine(Application.temporaryCachePath, "QuackQuack-T038-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory);
            previousPath = RunDirector.SavePathProvider; RunDirector.SavePathProvider = () => Path.Combine(directory,"save.json");
            yield return SceneManager.LoadSceneAsync(entry);
            for (int i = 0; i < 300; i++)
            {
                composition = Object.FindAnyObjectByType<GameplayHudComposition>();
                if (composition != null && composition.Ready) break; yield return null;
            }
            Assert.That(composition != null && composition.Ready, Is.True);
            hud = composition.GetComponent<GameplayHud>(); director = Object.FindAnyObjectByType<RunDirector>();
            GameBootstrap.Instance.ExternalClock = true;
            if (director != null) { director.AutomaticTick = false; director.Scheduler.enabled = false; }
            foreach (var runner in Object.FindObjectsByType<WeaponRunner>(FindObjectsSortMode.None)) runner.enabled = false;
        }
        private static readonly string[] Entries = { "Bootstrap", "RunBootstrap" };
        [UnityTest] public IEnumerator HalfMoonAimTracksTheRealShotAndKeepsItsDirectionAtRestAndPause()
        {
            yield return Load("Bootstrap");
            var player=Field<PlayerController>(composition,"player");var aim=player.GetComponentInChildren<PrimaryAimIndicator>();
            Assert.That(aim,Is.Not.Null);Assert.That(aim.GetComponentsInChildren<Collider2D>().Length,Is.Zero);
            var crescent=aim.transform.Find("Aim crescent").GetComponent<LineRenderer>();
            Assert.That(crescent.loop,Is.False);Assert.That(crescent.positionCount,Is.EqualTo(33));
            for(int i=0;i<crescent.positionCount;i++)
            {
                var point=(Vector2)crescent.GetPosition(i);
                Assert.That(point.magnitude,Is.EqualTo(aim.Radius).Within(.001f));
                Assert.That(Vector2.Angle(point,Vector2.right),Is.LessThanOrEqualTo(90.001f));
            }
            player.ApplyCommand(new QuackQuack.Core.Shared.PlayerCommand(Vector2.up,false));
            typeof(PlayerController).GetMethod("FixedUpdate",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(player,null);
            player.ApplyCommand(new QuackQuack.Core.Shared.PlayerCommand(Vector2.zero,false));yield return null;
            Assert.That(player.QuackFacing,Is.EqualTo(Vector2.up));
            Assert.That(Vector2.Angle(aim.transform.right,player.QuackFacing),Is.LessThan(.001f));
            var accepted=default(QuackQuack.Core.Combat.CombatEvent);
            Action<QuackQuack.Core.Combat.CombatEvent> capture=e=>{if(e.Type==QuackQuack.Core.Combat.CombatEventType.QuackActivated)accepted=e;};
            GameBootstrap.Instance.Events.Combat+=capture;
            try{Assert.That(player.ActivateQuack(),Is.True);}finally{GameBootstrap.Instance.Events.Combat-=capture;}
            Assert.That(accepted.Direction,Is.EqualTo(player.QuackFacing));
            var run=GameBootstrap.Instance.Run;run.TryTransition(RunPhase.Paused);
            player.ApplyCommand(new QuackQuack.Core.Shared.PlayerCommand(Vector2.down,false));yield return null;
            Assert.That(Vector2.Angle(aim.transform.right,Vector2.up),Is.LessThan(.001f));Assert.That(crescent.enabled,Is.True);
            composition.enabled=false;Assert.That(crescent.enabled,Is.False);
            composition.enabled=true;yield return null;
            Assert.That(player.GetComponentsInChildren<PrimaryAimIndicator>().Length,Is.EqualTo(1));Assert.That(crescent.enabled,Is.True);
            run.TryResume();run.TryTransition(RunPhase.Lost);yield return null;
            foreach(var renderer in aim.GetComponentsInChildren<Renderer>())Assert.That(renderer.enabled,Is.False);
        }
        [UnityTest] public IEnumerator RecoveryLockAndThresholdUseSnapshotAndSurvivePauseWithoutDuplicatingViews()
        {
            yield return Load("Bootstrap");
            var player=Field<PlayerController>(composition,"player");var run=GameBootstrap.Instance.Run;
            var fill=Field<Image>(hud,"breathFill");var track=fill.transform.parent;
            var locked=new QuackQuack.Core.Shared.HudSnapshot(100,100,-20,100,"","",1,false,"",default,true,.75f);
            hud.Render(locked);
            var marker=track.Find("Recovery threshold").GetComponent<Image>();
            var icon=track.Find("Recovery lock").GetComponent<ResourceIconGraphic>();
            Assert.That(marker.enabled&&icon.enabled,Is.True);Assert.That(marker.rectTransform.anchorMin.x,Is.EqualTo(.75f));
            Assert.That(fill.fillAmount,Is.Zero);int children=track.childCount;
            run.TryTransition(RunPhase.Paused);
            for(int i=0;i<100;i++)hud.Render(locked);
            Assert.That(track.childCount,Is.EqualTo(children));Assert.That(icon.enabled,Is.True);
            hud.FlashBreathRecoveryDenied();hud.Render(locked);Assert.That(fill.color.r,Is.GreaterThan(.9f));
            hud.Render(new QuackQuack.Core.Shared.HudSnapshot(100,100,75,100,"","",1));
            Assert.That(marker.enabled||icon.enabled,Is.False);
            hud.Render(locked);hud.Unbind();Assert.That(marker.enabled||icon.enabled,Is.False);
            hud.Bind(player.Snapshot);
        }
        [UnityTest] public IEnumerator SceneCompositionBindsResourcesAndHintsWithoutFallbackObjects([ValueSource(nameof(Entries))] string entry)
        {
            yield return Load(entry); var run = GameBootstrap.Instance.Run;
            var hints = Field<ContextualHintsView>(composition,"hints");
            Assert.That(hints.IsVisible, Is.True); Assert.That(Field<Text>(hints,"label").text, Does.Contain("MOVER").And.Contain("RELÍQUIAS"));
            Assert.That(Field<Text>(hud,"healthLabel"), Is.Null); Assert.That(Field<Text>(hud,"terrainLabel"), Is.Null);
            int count = hud.GetComponentsInChildren<RectTransform>(true).Length;
            for (int i = 0; i < 100; i++) hud.Render(Field<PlayerController>(composition,"player").Snapshot());
            Assert.That(hud.GetComponentsInChildren<RectTransform>(true).Length, Is.EqualTo(count));
            Assert.That(run.TryTransition(RunPhase.Paused), Is.True); double before = run.ElapsedSeconds;
            run.Advance(100); yield return null; Assert.That(hints.IsVisible, Is.False); Assert.That(run.ElapsedSeconds, Is.EqualTo(before));
            Assert.That(Field<Text>(hud,"statusLabel"), Is.Null, "T040: no redundant status footer, including while paused.");
            Assert.That(run.TryResume(), Is.True); run.Advance(Math.Max(0,10-run.ElapsedSeconds)); yield return null;
            Assert.That(hints.IsVisible, Is.False); composition.enabled = false; composition.enabled = true; yield return null;
            Assert.That(hints.IsVisible, Is.False); Assert.That(hud.GetComponentsInChildren<RectTransform>(true).Length, Is.EqualTo(count));
        }
        [UnityTest] public IEnumerator RejectedExhaustedQuackFlashesTheEmptyBreathTrackAndRestoresItsColors()
        {
            yield return Load("RunBootstrap");var player=Field<PlayerController>(composition,"player");
            for(int use=0;use<3;use++)
            {
                while(!player.QuackReady)yield return new WaitForFixedUpdate();
                Assert.That(player.ActivateQuack(),Is.True);
            }
            Assert.That(player.PrimaryAttack.RecoveryLocked,Is.True);
            hud.Render(player.Snapshot());
            var fill=Field<Image>(hud,"breathFill");var track=fill.transform.parent.GetComponent<Image>();
            var icon=Field<ResourceIconGraphic>(hud,"breathIcon");
            Color original=track.color;int children=hud.GetComponentsInChildren<RectTransform>(true).Length;
            Assert.That(fill.fillAmount,Is.Zero);
            float before=player.State.Breath.Current;
            Assert.That(player.ActivateQuack(),Is.False);hud.Render(player.Snapshot());
            Assert.That(track.color.r,Is.GreaterThan(.9f));Assert.That(track.color.g,Is.LessThan(.2f));
            Assert.That(icon.color.g,Is.LessThan(.2f));Assert.That(fill.fillAmount,Is.Zero);
            Assert.That(player.State.Breath.Current,Is.EqualTo(before));
            yield return new WaitForSecondsRealtime(.35f);hud.Render(player.Snapshot());
            Assert.That(track.color,Is.EqualTo(original));
            Assert.That(hud.GetComponentsInChildren<RectTransform>(true).Length,Is.EqualTo(children));
            Assert.That(player.ActivateQuack(),Is.False);hud.Render(player.Snapshot());
            Assert.That(track.color.g,Is.LessThan(.2f));
            composition.enabled=false;Assert.That(track.color,Is.EqualTo(original));
            Assert.That(player.ActivateQuack(),Is.False);hud.Render(player.Snapshot());
            Assert.That(track.color,Is.EqualTo(original),"An unbound HUD must not receive stale subscriptions.");
        }

        [UnityTest] public IEnumerator AuthoredSpecialViewReceivesDirectorBossHealthAndTerminalCleanup()
        {
            yield return Load("RunBootstrap"); var run = GameBootstrap.Instance.Run;
            run.Advance(Math.Max(0,900-run.ElapsedSeconds)); director.Advance(0,new Rect(-4,-3,8,6));
            Assert.That(director.Boss, Is.Not.Null);
            var player = Field<PlayerController>(composition,"player");
            director.Boss.transform.position = player.transform.position + Vector3.right * 2;
            Physics2D.SyncTransforms(); yield return null; yield return null;
            var view = Field<SpecialEnemyBarsView>(composition,"specials");
            Assert.That(view.VisibleCount, Is.EqualTo(1));
            Assert.That(view.TryGetBar(director.Boss.GetInstanceID(),director.Boss.LeaseId,out var bar), Is.True);
            director.Boss.TakeDamage(director.Boss.MaxHealth/4,player.GetInstanceID(),0); yield return null;
            Assert.That(bar.Find("Health track/Health fill").GetComponent<RectTransform>().anchorMax.x, Is.EqualTo(.75f));
            run.TryTransition(RunPhase.Paused); yield return null; Assert.That(view.VisibleCount, Is.EqualTo(1));
            director.TryAbandon(); yield return null; Assert.That(view.VisibleCount, Is.Zero);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (director != null) director.TryAbandon();
            if (GameBootstrap.Instance != null) Object.Destroy(GameBootstrap.Instance.gameObject);
            yield return null;
            var scene = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(SceneManager.CreateScene("After HUD composition"));
            if(scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            RunDirector.SavePathProvider = previousPath;
            string resolved = Path.GetFullPath(directory), prefix = Path.GetFullPath(Application.temporaryCachePath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            Assert.That(resolved.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) && Path.GetFileName(resolved).StartsWith("QuackQuack-T038-"), Is.True);
            if (Directory.Exists(resolved)) Directory.Delete(resolved,true);
        }
    }
}
