#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using QuackQuack.Core.Run;
using QuackQuack.Gameplay.Upgrades;
using QuackQuack.Systems.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
namespace QuackQuack.Tests.PlayMode
{
    public class RunSceneFlowTests
    {
        private string directory;
        private Func<string> previousPath;
        [UnitySetUp] public IEnumerator SetUp()
        {
            if (GameBootstrap.Instance != null) Object.Destroy(GameBootstrap.Instance.gameObject);
            yield return null;
            directory = Path.Combine(Path.GetTempPath(), "QuackQuack-T060Scene-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory);
            previousPath = RunDirector.SavePathProvider; RunDirector.SavePathProvider = () => Path.Combine(directory, "save.json");
            yield return SceneManager.LoadSceneAsync("RunBootstrap");
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            var director = Object.FindAnyObjectByType<RunDirector>(); if (director != null) director.TryAbandon();
            if (GameBootstrap.Instance != null) Object.Destroy(GameBootstrap.Instance.gameObject);
            yield return SceneManager.LoadSceneAsync("Bootstrap"); // Unload LakeRun while the injected path is still owned.
            yield return null;
            if (GameBootstrap.Instance != null) Object.Destroy(GameBootstrap.Instance.gameObject);
            yield return null; RunDirector.SavePathProvider = previousPath;
            string resolved = Path.GetFullPath(directory), temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            Assert.That(resolved.StartsWith(temp, StringComparison.OrdinalIgnoreCase), Is.True); Assert.That(Path.GetFileName(resolved), Does.StartWith("QuackQuack-T060Scene-"));
            if (Directory.Exists(resolved)) Directory.Delete(resolved, true);
        }
        [UnityTest] public IEnumerator FullSceneStartsOnceWithSingleClockControlsAndPersistentRelics()
        {
            RunDirector director = null;
            for (int i = 0; i < 240; i++) { director = Object.FindAnyObjectByType<RunDirector>(); if (director != null && director.Ready) break; yield return null; }
            Assert.That(director, Is.Not.Null); Assert.That(director.Ready, Is.True);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("LakeRun")); Assert.That(GameBootstrap.Instance.ExternalClock, Is.True);
            var hud = Object.FindAnyObjectByType<QuackQuack.Presentation.UI.GameplayHud>();
            Assert.That(hud, Is.Not.Null);
            var scaler = hud.GetComponent<UnityEngine.UI.CanvasScaler>();
            Assert.That(scaler, Is.Not.Null);
            Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1920, 1080)));
            var safe = hud.GetComponentInChildren<QuackQuack.Presentation.UI.SafeAreaController>();
            Assert.That(safe, Is.Not.Null, "Production LakeRun must retain the responsive HUD from Lake.");
            Assert.That(safe.transform.Find("Player vitals"), Is.Not.Null);
            Assert.That(safe.transform.Find("Clock"), Is.Not.Null);
            Assert.That(safe.transform.Find("Messages"), Is.Null, "T040: removed redundant status footer.");
            Assert.That(safe.transform.Find("Experience progress").GetComponent<RectTransform>().anchoredPosition.y, Is.EqualTo(12));
            var telemetry = director.GetComponent<QuackQuack.Systems.Diagnostics.PerformanceTelemetry>();
            Assert.That(telemetry, Is.Not.Null);
            Assert.That(telemetry.Capture(0), Is.True, "LakeRun must bind its live pools and scheduler.");
            Assert.That(telemetry.Latest.Enemies.Capacity, Is.GreaterThan(0));
            Assert.That(telemetry.Latest.BenchmarkTick, Is.EqualTo(-1));
            director.AutomaticTick = false; var run = GameBootstrap.Instance.Run;
            double before = run.ElapsedSeconds; yield return null; yield return null; Assert.That(run.ElapsedSeconds, Is.EqualTo(before));
            var relics = Object.FindAnyObjectByType<LakeRelics>(); relics.Show(true);
            string id = new List<string>(relics.Loadout.UnlockedIds)[0]; Assert.That(relics.Toggle(id), Is.True);
            yield return null; yield return null;
            Assert.That(File.Exists(Path.Combine(directory, "save.json")), Is.True);
            Capture("t060-loadout.png");
            relics.Show(false); yield return null; Capture("t060-scene.png");
            Assert.That(director.TryAbandon(), Is.True);
            Assert.That(director.Result.Outcome, Is.EqualTo(RunPhase.Abandoned)); yield return null;
            Assert.That(director.LastSave.Status, Is.EqualTo(QuackQuack.Systems.Save.SaveStatus.Success));
        }
        [UnityTest] public IEnumerator P02AuthoredLakeSpawnsKeepTheirBodiesOutOfSolidTerrain()
        {
            RunDirector director=null;
            for(int i=0;i<240;i++){director=Object.FindAnyObjectByType<RunDirector>();if(director!=null&&director.Ready)break;yield return null;}
            Assert.That(director!=null&&director.Ready,Is.True);
            director.AutomaticTick=false;director.Scheduler.enabled=false;
            Object.FindAnyObjectByType<QuackQuack.Gameplay.Weapons.WeaponRunner>().enabled=false;
            var spawns=director.Spawns;spawns.ActiveLimit=200;long request=100000;
            foreach(var definition in director.RunSettings.Catalog.CommonEnemies)
                Assert.That(spawns.TryEnqueue(new SpawnRequest(++request,"P02 scene",definition.Id,definition.PoolMaxSize,
                    director.RunSettings.SpawnRegion,5,QuackQuack.Core.Combat.EventPriority.Feedback,long.MaxValue)),Is.True);
            Physics2D.SyncTransforms();
            for(int tick=0;tick<50;tick++)spawns.Process(100000+tick,new Rect(-1,-1,2,2));
            Assert.That(spawns.ActiveCount,Is.GreaterThan(30));
            var filter=new ContactFilter2D{useTriggers=false,useLayerMask=true,layerMask=1<<8};
            var overlaps=new Collider2D[16];
            for(int i=0;i<spawns.Capacity;i++)if(spawns.TryGetActive(i,out var enemy,out _))
            {
                int count=enemy.Shape.OverlapCollider(filter,overlaps);
                for(int j=0;j<count;j++)
                    Assert.That(enemy.Shape.Distance(overlaps[j]).distance,Is.GreaterThanOrEqualTo(-.001f),
                        "P02 authored terrain: "+enemy.Definition.Id+" at "+enemy.Body.position+" overlaps "+overlaps[j].name);
            }
        }

        [UnityTest] public IEnumerator ProductionCompositionOwnsActualIndependentRandomSources()
        {
            RunDirector director = null;
            for (int i=0;i<240;i++) { director=Object.FindAnyObjectByType<RunDirector>(); if(director!=null&&director.Ready)break; yield return null; }
            Assert.That(director!=null&&director.Ready,Is.True); director.AutomaticTick=false;
            var sources=GameBootstrap.Instance.RandomStreams;
            sources.Spawn.NextUInt32(); sources.Offers.NextUInt32();
            var spawn=director.Spawns.ExportRandomState();
            Assert.That(spawn.StateBytes,Is.EqualTo(sources.Spawn.ExportState().StateBytes));
            Assert.That(spawn.DrawCount,Is.EqualTo(sources.Spawn.DrawCount));
            var upgrades=Object.FindAnyObjectByType<LakeBuildProgression>().Upgrades;
            Assert.That(upgrades.ExportRandomState().StateBytes,Is.EqualTo(sources.Offers.ExportState().StateBytes));
            long before=sources.Drops.DrawCount;
            // A raw draw verifies identity of the source owned by the production ledger.
            sources.Drops.NextDouble();
            Assert.That(director.ExportDropRandomState().DrawCount,Is.EqualTo(before+1));
            Assert.That(director.ExportDropRandomState().StateBytes,Is.EqualTo(sources.Drops.ExportState().StateBytes));
            Assert.That(director.Spawns.ExportRandomState().StateBytes,Is.EqualTo(spawn.StateBytes));
            Assert.That(sources.Terrain.DrawCount,Is.Zero); Assert.That(sources.AutoChoice.DrawCount,Is.Zero);
            var restored=QuackQuack.Core.Shared.SimulationRandomStreams.FromStates(sources.ExportStates());
            Assert.That(restored.Drops.ExportState().StateBytes,Is.EqualTo(director.ExportDropRandomState().StateBytes));
        }

        private static void Capture(string filename)
        {
            var camera = Camera.main; var target = new RenderTexture(1280, 720, 24); var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var previous = RenderTexture.active; var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new RenderMode[canvases.Length]; var cameras = new Camera[canvases.Length]; float aspect = camera.aspect;
            try
            {
                for (int i = 0; i < canvases.Length; i++) { modes[i] = canvases[i].renderMode; cameras[i] = canvases[i].worldCamera; if (modes[i] == RenderMode.ScreenSpaceOverlay) { canvases[i].renderMode = RenderMode.ScreenSpaceCamera; canvases[i].worldCamera = camera; canvases[i].planeDistance = 1; } }
                camera.targetTexture = target; camera.aspect = 1280f / 720; Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply();
                string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../Logs/", filename)); Directory.CreateDirectory(Path.GetDirectoryName(output)); File.WriteAllBytes(output, pixels.EncodeToPNG());
            }
            finally
            {
                for (int i = 0; i < canvases.Length; i++) { canvases[i].renderMode = modes[i]; canvases[i].worldCamera = cameras[i]; }
                camera.targetTexture = null; camera.aspect = aspect; RenderTexture.active = previous; Object.DestroyImmediate(pixels); Object.DestroyImmediate(target);
            }
        }
    }
}
#endif
