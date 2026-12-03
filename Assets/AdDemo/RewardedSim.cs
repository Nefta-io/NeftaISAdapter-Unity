using System;
using System.Globalization;
using System.Reflection;
using System.Threading.Tasks;
using Nefta;
using Unity.Services.LevelPlay;
using UnityEngine;
using UnityEngine.UI;

namespace AdDemo
{
    public class RewardedSim : MonoBehaviour
    {
        private const string AdUnitA = "Track A";
        private const string AdUnitB = "Track B";
        
        private readonly Color DefaultColor = new Color(0.6509804f, 0.1490196f, 0.7490196f, 1f);
        private readonly Color FillColor = Color.green;
        private readonly Color NoFillColor = Color.red;

        private enum State
        {
            Idle,
            LoadingWithInsights,
            Loading,
            Ready,
            Shown
        }
        
        private class Track
        {
            public readonly string AdUnitId;
            public SLevelPlayRewardedAd Rewarded;
            public State State;
            public AdInsight Insight;
            public double Revenue;

            public Track(string adUnitId)
            {
                AdUnitId = adUnitId;
            }
            
            public void Load()
            {
                Rewarded.OnAdLoaded += OnAdLoaded;
                Rewarded.OnAdLoadFailed += OnAdLoadFailed;
                Rewarded.OnAdDisplayed += OnAdDisplayed;
                Rewarded.OnAdDisplayFailed += OnAdDisplayFailed;
                Rewarded.OnAdClicked += OnAdClicked;
                Rewarded.OnAdRewarded += OnAdRewarded;
                Rewarded.OnAdInfoChanged += OnAdInfoChanged;
                Rewarded.OnAdClosed += OnAdClosed;
                Rewarded.LoadAd();
            }
            
            private void OnAdLoadFailed(LevelPlayAdError error)
            {
                Adapter.OnExternalMediationRequestFailed(error);

                Instance.SetStatus($"OnAdLoadFailed {AdUnitId}: {error}");

                Rewarded = null;
                RestartAfterFailedLoad();
            }

            public void RestartAfterFailedLoad()
            {
                _ = RetryLoadWithDelay();

                Instance.OnTrackLoad(false);
            }
        
            private async Task RetryLoadWithDelay()
            {
                await Task.Delay((int)(Adapter.GetRetryDelayInSeconds(Insight, AdUnitId) * 1000));
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    return;
                }
#endif
                State = State.Idle;
                Instance.RetryLoadTracks();
            }
            
            private void OnAdLoaded(LevelPlayAdInfo info)
            {
                Adapter.OnExternalMediationRequestLoaded(info);
                
                Instance.SetStatus($"Loaded {AdUnitId} at: {info.Revenue}");

                Insight = null;
                Revenue = info.Revenue ?? 0;
                State = State.Ready;

                Instance.OnTrackLoad(true);
            }
        
            private void OnAdClicked(LevelPlayAdInfo info)
            {
                Adapter.OnLevelPlayClick(info);
            
                Instance.SetStatus($"OnAdClicked {info}");
            }
            
            private void OnAdDisplayFailed(LevelPlayAdDisplayInfoError error)
            {
                Instance.SetStatus($"OnAdDisplayFailed {error}");
                
                State = State.Idle;
                Instance.RetryLoadTracks();
            }

            private void OnAdDisplayed(LevelPlayAdInfo info)
            {
                Instance.SetStatus($"OnAdDisplayed {info}");
            }
            
            private void OnAdRewarded(LevelPlayAdInfo info, LevelPlayReward reward)
            {
                Instance.SetStatus($"OnAdRewarded {info}: {reward}");
            }

            private void OnAdInfoChanged(LevelPlayAdInfo info)
            {
                Instance.SetStatus($"OnAdInfoChanged {info}");
            }
        
            private void OnAdClosed(LevelPlayAdInfo info)
            {
                Instance.SetStatus($"OnAdClosed {info}");

                State = State.Idle;
                Instance.RetryLoadTracks();
            }
        }
        
        private Track _trackA;
        private Track _trackB;
        private bool _isFirstRequest = true;
        private bool _isFirstResponseReceived;
        
        [Header("Controls")]
        [SerializeField] private RectTransform _rootRect;
        [SerializeField] private Toggle _load;
        [SerializeField] private Button _show;
        [SerializeField] private Text _status;
        
        [Header("Track A")]
        [SerializeField] private Image _aFill2Renderer;
        [SerializeField] private Button _aFill2;
        [SerializeField] private Image _aFill1Renderer;
        [SerializeField] private Button _aFill1;
        [SerializeField] private Image _aNoFillRenderer;
        [SerializeField] private Button _aNoFill;
        [SerializeField] private Image _aOtherRenderer;
        [SerializeField] private Button _aOther;
        [SerializeField] private Text _aStatus;
        
        [Header("Track B")]
        [SerializeField] private Image _bFill2Renderer;
        [SerializeField] private Button _bFill2;
        [SerializeField] private Image _bFill1Renderer;
        [SerializeField] private Button _bFill1;
        [SerializeField] private Image _bNoFillRenderer;
        [SerializeField] private Button _bNoFill;
        [SerializeField] private Image _bOtherRenderer;
        [SerializeField] private Button _bOther;
        [SerializeField] private Text _bStatus;
        
        public static RewardedSim Instance;
        
        public void OnAdLogicReady()
        {
            _load.interactable = true;
        }

        private void LoadTracks()
        {
            LoadTrack(_trackA, _trackB.State);
            LoadTrack(_trackB, _trackA.State);

            var stopWaitingForFirstResponseAfter = Adapter.FirstResponseTimeoutRewardedMs;
            if (_isFirstRequest && stopWaitingForFirstResponseAfter > 0)
            {
                _isFirstRequest = false;
                _ = ForceStartSecondTrack(stopWaitingForFirstResponseAfter);
            }
        }

        private async Task ForceStartSecondTrack(int stopWaitingForFirstResponseAfter)
        {
            await Task.Delay(stopWaitingForFirstResponseAfter);
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                return;
            }
#endif
            if (!_isFirstResponseReceived)
            {
                _isFirstResponseReceived = true;
                LoadTracks();
            }
        }

        private void LoadTrack(Track track, State otherState)
        {
            if (track.State == State.Idle)
            {
                if (otherState == State.LoadingWithInsights || otherState == State.Shown)
                {
                    if (_isFirstResponseReceived)
                    {
                        LoadDefault(track);
                    }
                }
                else
                {
                    GetInsightsAndLoad(track); 
                }
            }
        }
        
        private void GetInsightsAndLoad(Track track)
        {
            track.State = State.LoadingWithInsights;
            
            Adapter.GetInsights(Insights.Rewarded, track.Insight, (Insights insights) =>
            {
                var insight = insights._rewarded;
                SetStatus($"Load with Insights: {insight}");
                if (insight != null)
                {
                    track.Insight = insights._rewarded;
                    if (track.Insight._floorPrice >= 0)
                    {
                        var config = new SLevelPlayRewardedAd.Config.Builder()
                            .SetBidFloor(track.Insight._floorPrice)
                            .Build();
                        track.Rewarded = new SLevelPlayRewardedAd(track.AdUnitId, config);
                    }
                    else
                    {
                        track.Rewarded = new SLevelPlayRewardedAd(track.AdUnitId);
                    }

                    Adapter.OnExternalMediationRequest(track.Rewarded, track.Insight);

                    track.Load();
                }
                else
                {
                    track.RestartAfterFailedLoad();
                }
            });
        }
        
        private void LoadDefault(Track track)
        {
            track.State = State.Loading;
            
            SetStatus($"Loading {track.AdUnitId} as Default");
            
            track.Rewarded = new SLevelPlayRewardedAd(track.AdUnitId);
            
            Adapter.OnExternalMediationRequest(track.Rewarded);
            
            track.Load();
        }
        
        public void Init()
        {
            Instance = this;
            
            _trackA = new Track(AdUnitA);
            _trackB = new Track(AdUnitB);
            
            ToggleTrackA(false);
            _aFill2.onClick.AddListener(() => { SimOnAdLoadedEvent(_trackA, true); });
            _aFill1.onClick.AddListener(() => { SimOnAdLoadedEvent(_trackA, false); });
            _aNoFill.onClick.AddListener(() => { SimOnAdFailedEvent(_trackA, 2); });
            _aOther.onClick.AddListener(() => { SimOnAdFailedEvent(_trackA, 0); });
            
            ToggleTrackB(false);
            _bFill2.onClick.AddListener(() => { SimOnAdLoadedEvent(_trackB, true); });
            _bFill1.onClick.AddListener(() => { SimOnAdLoadedEvent(_trackB, false); });
            _bNoFill.onClick.AddListener(() => { SimOnAdFailedEvent(_trackB, 2); });
            _bOther.onClick.AddListener(() => { SimOnAdFailedEvent(_trackB, 0); });
            
            
            _load.onValueChanged.AddListener(OnLoadChanged);
            _show.onClick.AddListener(OnShowClick);
            
            _show.interactable = false;
            
            gameObject.SetActive(true);
        }
        
        private void OnLoadChanged(bool isOn)
        {
            if (isOn)
            {
                LoadTracks();   
            }
            else
            {
                if (_trackA.State != State.Ready)
                {
                    _trackA.State = State.Idle;
                }

                if (_trackB.State != State.Ready)
                {
                    _trackB.State = State.Idle;
                }
            }
        }
        
        private void OnShowClick()
        {
            var isShown = false;
            if (_trackA.State == State.Ready)
            {
                if (_trackB.State == State.Ready && _trackB.Revenue > _trackA.Revenue)
                {
                    isShown = TryShow(_trackB);
                }
                if (!isShown)
                {
                    isShown = TryShow(_trackA);
                }
            }
            if (!isShown && _trackB.State == State.Ready)
            {
                TryShow(_trackB);
            }
            
            UpdateShowButton();
        }
        
        private bool TryShow(Track track)
        {
            track.Revenue = -1;
            if (track.Rewarded.IsAdReady())
            {
                SetStatus($"Showing {track.AdUnitId}");
                track.State = State.Shown;
                track.Rewarded.ShowAd(track.AdUnitId);
                return true;
            }
            track.State = State.Idle;
            RetryLoadTracks();
            return false;
        }
        
        public void RetryLoadTracks()
        {
            if (_load.isOn)
            {
                LoadTracks();
            }
        }

        public void OnTrackLoad(bool success)
        {
            if (success)
            {
                UpdateShowButton();
            }

            _isFirstResponseReceived = true;
            RetryLoadTracks();
        }
        
        private void SetStatus(string status)
        {
            _status.text = status;
            Debug.Log($"NeftaPluginISSimulator: {status}");
        }
        
        private void UpdateShowButton()
        {
            _show.interactable = _trackA.State == State.Ready || _trackB.State == State.Ready;
        }

        public class SLevelPlayRewardedAd : LevelPlayRewardedAd
        {
            public class Internal : IPlatformRewardedAd
            {
                public string _adUnitId;
                public string _adId;
                public string _auctionId;
                public string _json;

                public com.unity3d.mediation.LevelPlayAdInfo AdInfo;
            
                public Internal(string adUnitId)
                {
                    _adUnitId = adUnitId;
                    _adId = Guid.NewGuid().ToString();
                    _auctionId = "a_" + _adId;
                }
                
                public void Dispose()
                {
                }
                
                public event Action<com.unity3d.mediation.LevelPlayAdInfo> OnAdLoaded;
                public event Action<com.unity3d.mediation.LevelPlayAdError> OnAdLoadFailed;
                public event Action<com.unity3d.mediation.LevelPlayAdInfo> OnAdDisplayed;
                public event Action<com.unity3d.mediation.LevelPlayAdInfo> OnAdClosed;
                public event Action<com.unity3d.mediation.LevelPlayAdInfo> OnAdClicked;
                public event Action<com.unity3d.mediation.LevelPlayAdInfo, com.unity3d.mediation.LevelPlayReward> OnAdRewarded;
                public event Action<com.unity3d.mediation.LevelPlayAdDisplayInfoError> OnAdDisplayFailed;
                public event Action<com.unity3d.mediation.LevelPlayAdInfo> OnAdInfoChanged;
                
                public string AdId => _adId;
                public string AdUnitId => _adUnitId;
                
                public new void LoadAd()
                {
                    if (AdUnitId == AdUnitA)
                    {
                        var floor = Instance._trackA.Insight?._floorPrice ?? -1;

                        Instance.ToggleTrackA(true);
                        Instance._aStatus.text = $"{AdUnitId} loading " + (floor >= 0 ? "as Optimized" : "as Default");
                    }
                    else
                    {
                        var floor = Instance._trackB.Insight?._floorPrice ?? -1;

                        Instance.ToggleTrackB(true);
                        Instance._bStatus.text = $"{AdUnitId} loading " + (floor >= 0 ? "as Optimized" : "as Default");
                    }
                }

                public void ShowAd(string placementName)
                {
                    var adInfo = AdInfo;
                    AdInfo = null;
                    
                    var type = typeof(LevelPlayImpressionData);
                    var ctor = type.GetConstructor(
                        BindingFlags.NonPublic | BindingFlags.Instance,
                        null,
                        new[] { typeof(string) },
                        null);
                    var impression = (LevelPlayImpressionData)ctor.Invoke(new object[] { _json });
                    Adapter.OnLevelPlayImpression(impression);
                    
                    NativeAd.ShowAd("Rewarded",
                        () =>
                        {
                            if (AdUnitId == AdUnitA)
                            {
                                Instance.ToggleTrackA(true);
                                Instance.ToggleTrackA(false);
                            }
                            else
                            {
                                Instance.ToggleTrackB(true);
                                Instance.ToggleTrackB(false);
                            }
                            
                            OnAdDisplayed?.Invoke(adInfo);
                        },
                        () => { OnAdClicked?.Invoke(adInfo); },
                        () =>
                        {
                            var type = typeof(com.unity3d.mediation.LevelPlayReward);
                            var ctor = type.GetConstructor(
                                BindingFlags.NonPublic | BindingFlags.Instance,
                                null,
                                new[] { typeof(string), typeof(int) },
                                null);
                            var reward = (com.unity3d.mediation.LevelPlayReward)ctor.Invoke(new object[] { "sim reward", 1 });
                            OnAdRewarded?.Invoke(adInfo, reward);
                        },
                        () =>
                        {
                            OnAdClosed?.Invoke(adInfo);
                        });

                    if (AdUnitId == AdUnitA)
                    {
                        Instance._aStatus.text = "Showing A";
                    }
                    else
                    {
                        Instance._bStatus.text = "Showing B";
                    }
                }

                public bool IsAdReady()
                {
                    return AdInfo != null;
                }
                
                public void TriggerAdLoad(double revenue)
                {
                    _json = $"{{\"adId\":\"{AdId}\",\"adUnitId\":\"{AdUnitId}\",\"auctionId\":\"{_auctionId}\",\"revenue\":{revenue.ToString(CultureInfo.InvariantCulture)},\"precision\":\"BID\",\"adNetwork\":\"simulator network\",\"adFormat\":\"rewarded-video\",\"creativeId\":\"simulator creative\"}}";
                    var type = typeof(com.unity3d.mediation.LevelPlayAdInfo);
                    var ctor = type.GetConstructor(
                        BindingFlags.NonPublic | BindingFlags.Instance,
                        null,
                        new[] { typeof(string) },
                        null);
                    AdInfo = (com.unity3d.mediation.LevelPlayAdInfo)ctor.Invoke(new object[] { _json });

                    OnAdLoaded?.Invoke(AdInfo);
                }

                public void TriggerAdLoadFailed(int status)
                {
                    var type = typeof(com.unity3d.mediation.LevelPlayAdError);
                    var ctor = type.GetConstructor(
                        BindingFlags.NonPublic | BindingFlags.Instance,
                        null,
                        new[] { typeof(string) },
                        null);
                    var json = $"{{\"errorCode\":{(status == 2 ? 509 : 100)},\"errorMessage\":\"simulator message\",\"adUnitId\":\"{AdUnitId}\",\"adId\":\"{AdId}\"}}";
                    var error = (com.unity3d.mediation.LevelPlayAdError)ctor.Invoke(new object[] { json });

                    OnAdLoadFailed?.Invoke(error);
                }
            }
            
            public Internal _internal;
            
            public SLevelPlayRewardedAd(string adUnitId) : base(adUnitId)
            {
                Set(adUnitId);
            }

            public SLevelPlayRewardedAd(string adUnitId, Config config) : base(adUnitId, config)
            {
                Set(adUnitId);
            }
            
            private void Set(string adUnitId)
            {
                _internal = new Internal(adUnitId);
                
                var internalField = typeof(LevelPlayRewardedAd).GetField("m_RewardedAd", BindingFlags.Instance | BindingFlags.NonPublic);
                internalField.SetValue(this, _internal);
                
                var setupMethod = typeof(LevelPlayRewardedAd).GetMethod("SetupEvents", BindingFlags.Instance | BindingFlags.NonPublic);
                setupMethod.Invoke(this, null);
            }
        }
        
        private void SimOnAdLoadedEvent(Track request, bool high)
        {
            var revenue = high ? 0.002 : 0.001;
            if (request.Rewarded._internal.AdInfo != null)
            {
                request.Rewarded._internal.AdInfo = null;
                if (request == _trackA)
                {
                    if (high)
                    {
                        _aFill2Renderer.color = DefaultColor;
                        _aFill2.interactable = false;
                    }
                    else
                    {
                        _aFill1Renderer.color = DefaultColor;
                        _aFill1.interactable = false;
                    }
                }
                if (request == _trackB)
                {
                    if (high)
                    {
                        _bFill2Renderer.color = DefaultColor;
                        _bFill2.interactable = false;
                    }
                    else
                    {
                        _bFill1Renderer.color = DefaultColor;
                        _bFill1.interactable = false;
                    }
                }
                return;
            }
            
            if (request == _trackA)
            {
                ToggleTrackA(false);
                if (high)
                {
                    _aFill2Renderer.color = FillColor;
                    _aFill2.interactable = true;
                }
                else
                {
                    _aFill1Renderer.color = FillColor;
                    _aFill1.interactable = true;
                }
                _aStatus.text = $"{request.AdUnitId} loaded {revenue}";
            }
            else
            {
                ToggleTrackB(false);
                if (high)
                {
                    _bFill2Renderer.color = FillColor;
                    _bFill2.interactable = true;
                }
                else
                {
                    _bFill1Renderer.color = FillColor;
                    _bFill1.interactable = true;
                }
                _bStatus.text = $"{request.AdUnitId} loaded {revenue}";
            }
            
            request.Rewarded._internal.TriggerAdLoad(revenue);
        }

        private void ToggleTrackA(bool isOn)
        {
            _aFill2.interactable = isOn;
            _aFill1.interactable = isOn;
            _aNoFill.interactable = isOn;
            _aOther.interactable = isOn;
            if (isOn)
            {
                _aFill2Renderer.color = DefaultColor;
                _aFill1Renderer.color = DefaultColor;
                _aNoFillRenderer.color = DefaultColor;
                _aOtherRenderer.color = DefaultColor;
            }
        }

        private void ToggleTrackB(bool isOn)
        {
            _bFill2.interactable = isOn;
            _bFill1.interactable = isOn;
            _bNoFill.interactable = isOn;
            _bOther.interactable = isOn;
            if (isOn)
            {
                _bFill2Renderer.color = DefaultColor;
                _bFill1Renderer.color = DefaultColor;
                _bNoFillRenderer.color = DefaultColor;
                _bOtherRenderer.color = DefaultColor;
            }
        }
        
        private void SimOnAdFailedEvent(Track track, int status)
        {
            if (track == _trackA)
            {
                if (status == 2)
                {
                    _aNoFillRenderer.color = NoFillColor;
                }
                else
                {
                    _aOtherRenderer.color = NoFillColor;
                }
                _aStatus.text = $"{track.AdUnitId} failed";
                ToggleTrackA(false);
            }
            else
            {
                if (status == 2)
                {
                    _bNoFillRenderer.color = NoFillColor;
                }
                else
                {
                    _bOtherRenderer.color = NoFillColor;
                }
                //_simBFloor = -1;
                _bStatus.text = $"{track.AdUnitId} failed";
                ToggleTrackB(false);
            }
            
            track.Rewarded._internal.TriggerAdLoadFailed(status); 
        }
    }
}