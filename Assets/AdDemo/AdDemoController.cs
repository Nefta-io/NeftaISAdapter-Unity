using Nefta;
using Unity.Services.LevelPlay;
using UnityEngine;
using UnityEngine.UI;

namespace AdDemo
{
    public class AdDemoController : MonoBehaviour
    {
#if UNITY_IOS
        private const string _neftaAppId = "5717797661310976";
#else // UNITY_ANDROID
        private const string _neftaAppId = "5657497763315712";
#endif

        private enum TestGroup
        {
            Control,
            Optimized,
            NeftaDecides,
            Simulator
        }
        
        [SerializeField] private Text _title;
        [SerializeField] private Button _testSuiteButton;
        
        [SerializeField] private GameObject _groupPanel;
        [SerializeField] private Button _defaultButton;
        [SerializeField] private Button _optimizedButton;
        [SerializeField] private Button _indifferentButton;
        [SerializeField] private Button _simulatorButton;
        
        [SerializeField] private InterstitialUi _interstitialUi;
        [SerializeField] private RewardedUi _rewardedUi;
        
        [SerializeField] private InterstitialSim _interstitialSimulator;
        [SerializeField] private RewardedSim _rewardedSimulator;

        private bool _isLevelPlayReady;
        private bool _isNeftaReady;
        private InitConfiguration _neftaConfig;
        private bool _groupChosen;
        private bool _adLogicStarted;
        private TestGroup _testGroup;
        
        private void Awake()
        {
            _title.text = $"LevelPlay Integration {LevelPlay.PluginVersion}";
            
            Adapter.EnableLogging(true);
            Adapter.InitWithAppId(_neftaAppId, config =>
            {
                Debug.Log($"[NeftaPluginIS] Nefta initialized nuid: {config._nuid}");
                _neftaConfig = config;
                _isNeftaReady = true;

                if (_groupChosen && _testGroup == TestGroup.NeftaDecides)
                {
                    StartAdLogic(config._isSessionOptimized);
                }
                OnAdLogicReady();
            });
            
            IronSource.Agent.setMetaData("is_test_suite", "enable");
            LevelPlay.OnInitSuccess += OnInitSuccess;
            LevelPlay.OnInitFailed += OnInitFailed;
            var demoConfig = Resources.Load<DemoConfig>("DemoConfig");
            if (demoConfig != null)
            {
                var apiKey = demoConfig.GetApiKey();
                LevelPlay.Init(apiKey);
                
                LevelPlay.ValidateIntegration();
            }
            
            _testSuiteButton.onClick.AddListener(OnTestSuiteClick);
            
            _defaultButton.onClick.AddListener(() => ChooseGroup(TestGroup.Control));
            _optimizedButton.onClick.AddListener(() => ChooseGroup(TestGroup.Optimized));
            _indifferentButton.onClick.AddListener(() => ChooseGroup(TestGroup.NeftaDecides));
            _simulatorButton.onClick.AddListener(() => ChooseGroup(TestGroup.Simulator));
        }

        private void OnInitSuccess(com.unity3d.mediation.LevelPlayConfiguration configuration)
        {
            Debug.Log("[NeftaPluginIS] OnInitSuccess " + configuration);
            _isLevelPlayReady = true;
            OnAdLogicReady();
        }

        private void OnAdLogicReady()
        {
            if (_isLevelPlayReady && _isNeftaReady)
            {
                _interstitialUi.OnAdLogicReady();
                _rewardedUi.OnAdLogicReady();

                _interstitialSimulator.OnAdLogicReady();
                _rewardedSimulator.OnAdLogicReady();
            }
        }

        private void ChooseGroup(TestGroup testGroup)
        {
            _groupPanel.SetActive(false);
            _groupChosen = true;
            _testGroup = testGroup;

            if (testGroup == TestGroup.Simulator)
            {
                Adapter.SetInterstitialLogic(true);
                Adapter.SetRewardedLogic(true);
                _interstitialSimulator.Init();
                _rewardedSimulator.Init();

                _isLevelPlayReady = true;
                OnAdLogicReady();
                return;
            }
            if (testGroup == TestGroup.Control)
            {
                StartAdLogic(false);
            }
            else if (testGroup == TestGroup.Optimized)
            {
                StartAdLogic(true);
            }
            else if (testGroup == TestGroup.NeftaDecides && _isNeftaReady)
            {
                StartAdLogic(_neftaConfig._isSessionOptimized);
            }
        }

        private void StartAdLogic(bool isOptimized)
        {
            if (_adLogicStarted)
            {
                return;
            }
            _adLogicStarted = true;

            Debug.Log("[NeftaPluginIS] Starting LevelPlay as " + (isOptimized ? "optimized" : "control"));
            Adapter.SetInterstitialLogic(isOptimized);
            Adapter.SetRewardedLogic(isOptimized);
            if (isOptimized)
            {
                _interstitialUi.Init(new InterstitialOptimized());
                _rewardedUi.Init(new RewardedOptimized());
            }
            else
            {
                _interstitialUi.Init(new InterstitialDefault());
                _rewardedUi.Init(new RewardedDefault());
            }
        }

        private void OnInitFailed(LevelPlayInitError error)
        {
            Debug.Log("OnInitFailed: "+ error);
        }
        
        private void OnApplicationPause(bool isPaused)
        {
            LevelPlay.SetPauseGame(isPaused);
        }
        
        private void OnTestSuiteClick()
        {
            LevelPlay.LaunchTestSuite();
        }
    }
}
