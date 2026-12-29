using System;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Pooling;
using QuackQuack.Systems.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using QuackQuack.Presentation.Terrain;

namespace QuackQuack.Systems.Run
{
    public enum BootstrapMode { NewGame, Restore }
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private int seed = 42;
        [SerializeField] private bool loadLake = true;
        [SerializeField] private string lakeScene = "Lake";
        [SerializeField] private bool limitTo30Fps;
        public bool ExternalClock { get; set; }
        public static GameBootstrap Instance { get; private set; }
        public RunState Run { get; private set; }
        public SimulationRandomStreams RandomStreams { get; private set; }
        // Legacy training composition consumes the same owned spawn stream.
        public RandomStream Random => RandomStreams.Spawn;
        public GameplayEventBus Events { get; private set; }
        public PoolService Pools { get; private set; }
        public BootstrapMode Mode { get; private set; }
        public SessionRestoreContext RestoreContext { get; private set; }
        public bool RestoreReady => Mode==BootstrapMode.Restore && RestoreContext!=null && RestoreContext.IsReady;

        public void ConfigureRestore(SessionRestoreContext context)
        {
            if(context==null)throw new ArgumentNullException(nameof(context));
            if(gameObject.activeSelf||transform.parent!=null||Run!=null||RestoreContext!=null||Instance!=null ||
                context.Phase!=SessionRestorePhase.Validated)
                throw new InvalidOperationException("Restore needs an uninitialized inactive root and a validated context.");
            Mode=BootstrapMode.Restore;RestoreContext=context;
        }
        internal void ActivateRestore(SessionRestoreContext context)
        {
            if(RestoreContext!=context||context.Phase!=SessionRestorePhase.ValidatingRestored||Instance!=null)
                throw new InvalidOperationException("Restore bootstrap cannot be published.");
            gameObject.SetActive(true);
            if(Instance!=this||Run!=context.Run||RandomStreams!=context.RandomStreams)
                throw new InvalidOperationException("Restore bootstrap did not bind the staged services.");
        }
        internal void AbortRestore(SessionRestoreContext context)
        {
            if(RestoreContext!=context)return;
            gameObject.SetActive(false);
            if(Instance==this)Instance=null;
            // Keep the failed Restore marker. Never fall back to a fresh run.
            Run=null;RandomStreams=null;Events=null;Pools=null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Application.targetFrameRate = limitTo30Fps ? 30 : 60;
            DontDestroyOnLoad(gameObject);
            if(Mode==BootstrapMode.Restore)
            {
                Run=RestoreContext.Run;RandomStreams=RestoreContext.RandomStreams;
                Events=RestoreContext.Events;Pools=RestoreContext.Pools;ExternalClock=true;
                return;
            }
            Events = new GameplayEventBus();
            Pools = new PoolService();
            Run = new RunState(seed);
            RandomStreams = new SimulationRandomStreams(seed);
            SceneManager.sceneLoaded += BindWater;
        }

        private void Start()
        {
            if (Instance != this || Mode==BootstrapMode.Restore) return;
            if (loadLake && SceneManager.GetActiveScene().name != lakeScene) SceneManager.LoadScene(lakeScene);
            if (lakeScene != "LakeRun") Run.TryTransition(RunPhase.Playing);
            BindWater(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private void BindWater(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var water in root.GetComponentsInChildren<LakeWaterAnimation>(true)) water.Bind(Run);
        }

        private void Update() { if (Instance == this && Mode==BootstrapMode.NewGame && !ExternalClock) Run.Advance(Time.deltaTime); }

        private void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= BindWater;
            Pools.Dispose();
            Events.Clear();
            if(Mode==BootstrapMode.Restore)RestoreContext.Dispose();
            Instance = null;
        }
    }
}
