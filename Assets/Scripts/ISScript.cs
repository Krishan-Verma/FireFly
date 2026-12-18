using System;
using System.Collections;
using System.Threading;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Rewarded ads through Google AdMob. The class keeps its old name because buttons in the Game and
// Main Menu scenes call ISScript.ShowRewardedAd.
public class ISScript : MonoBehaviour
{
    // FireFly's rewarded ad unit ("FireFly Revive" in AdMob) in release builds. Development builds use
    // Google's sample unit instead, so testing on a real phone never requests or taps real ads, which
    // AdMob treats as invalid traffic. The AdMob app ID is set in Assets > Google Mobile Ads > Settings.
    const string releaseRewardedAdUnitId = "ca-app-pub-5212675031474880/7947449688";
    const string testRewardedAdUnitId = "ca-app-pub-3940256099942544/5224354917";
    static string RewardedAdUnitId => Debug.isDebugBuild ? testRewardedAdUnitId : releaseRewardedAdUnitId;

    public GameObject AdPanel;
    public GameObject NoAdPanel;
    [Tooltip("Optional. Opens Google's privacy options form; shown only where the user must be able to change consent (EEA, UK).")]
    public GameObject PrivacyButton;
    public static ISScript Instance;

    public static event Action OnAdRewarded;

    // ISScript is placed in several scenes, but consent, the SDK and the ad are set up once per session.
    static bool isInitStarted;
    static bool isAdsInitStarted;
    static bool isAdsInitialized;
    static bool isLoading;
    static RewardedAd rewardedAd;
    static bool isRewardEarned;

    // The ads and consent SDKs call back on their own threads; Unity objects may only be touched on the main thread.
    static SynchronizationContext mainThread;

    private void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        UpdatePrivacyButton();
        if (isInitStarted)
        {
            LoadRewardedAd();
            return;
        }

        isInitStarted = true;
        mainThread = SynchronizationContext.Current;
#if !UNITY_EDITOR
        GatherConsentAndInitialize();
#endif
    }

    static void RunOnMainThread(Action action)
    {
        mainThread.Post(_ => action(), null);
    }

    // Google's consent SDK decides whether ads may be requested (it matters in the EEA, UK and Switzerland).
    // FireFly is made for children, so every player is reported as under the age of consent.
    static void GatherConsentAndInitialize()
    {
        var request = new ConsentRequestParameters { TagForUnderAgeOfConsent = true };
        ConsentInformation.Update(request, updateError => RunOnMainThread(() =>
        {
            if (updateError != null)
            {
                Debug.LogWarning("Consent info update failed: " + updateError.Message);
                InitializeAdsIfAllowed();
                return;
            }

            ConsentForm.LoadAndShowConsentFormIfRequired(formError => RunOnMainThread(() =>
            {
                if (formError != null)
                    Debug.LogWarning("Consent form failed: " + formError.Message);
                if (Instance != null)
                    Instance.UpdatePrivacyButton();
                InitializeAdsIfAllowed();
            }));
        }));

        // Consent given in an earlier session lets ads start loading while the update runs.
        InitializeAdsIfAllowed();
    }

    static void InitializeAdsIfAllowed()
    {
        if (isAdsInitStarted || !ConsentInformation.CanRequestAds())
            return;

        isAdsInitStarted = true;
        // FireFly is made for children. Google Play's Families policy and AdMob require every ad request
        // to be treated as for a child (no personalised ads) and limited to ads suitable for all ages.
        MobileAds.SetRequestConfiguration(new RequestConfiguration
        {
            AgeRestrictedTreatment = AgeRestrictedTreatment.Child,
            MaxAdContentRating = MaxAdContentRating.G,
        });
        MobileAds.Initialize(status => RunOnMainThread(() =>
        {
            isAdsInitialized = true;
            LoadRewardedAd();
        }));
    }

    static void LoadRewardedAd()
    {
        if (!isAdsInitialized || isLoading || (rewardedAd != null && rewardedAd.CanShowAd()))
            return;

        // A rewarded ad can be shown only once.
        rewardedAd?.Destroy();
        rewardedAd = null;
        isLoading = true;

        RewardedAd.Load(RewardedAdUnitId, new AdRequest(), (ad, error) => RunOnMainThread(() =>
        {
            isLoading = false;
            if (error != null || ad == null)
            {
                Debug.LogWarning("Rewarded ad failed to load: " + error?.GetMessage());
                return;
            }

            rewardedAd = ad;
            ad.OnAdFullScreenContentClosed += () => RunOnMainThread(() =>
            {
                if (Instance != null)
                    Instance.StartCoroutine(Instance.OfferAdAgainIfNotRewarded());
                LoadRewardedAd();
            });
            ad.OnAdFullScreenContentFailed += showError => RunOnMainThread(() =>
            {
                Debug.LogWarning("Rewarded ad failed to show: " + showError?.GetMessage());
                if (Instance != null)
                    Instance.ShowNoAdPanel();
                LoadRewardedAd();
            });
        }));
    }

    //Rewarded
    public void ShowRewardedAd()
    {
        isRewardEarned = false;
#if UNITY_EDITOR
        // Stand-in for a real ad, so the revive flow can be tested in the Editor without the ads SDK.
        StartCoroutine(ShowEditorTestAd());
#else
        if (rewardedAd != null && rewardedAd.CanShowAd())
        {
            rewardedAd.Show(reward => RunOnMainThread(GrantReward));
        }
        else
        {
            ShowNoAdPanel();
            LoadRewardedAd();
        }
#endif
    }

    // For PrivacyButton's OnClick.
    public void ShowPrivacyOptions()
    {
        ConsentForm.ShowPrivacyOptionsForm(error => RunOnMainThread(() =>
        {
            if (error != null)
                Debug.LogWarning("Privacy options form failed: " + error.Message);
            UpdatePrivacyButton();
        }));
    }

    void UpdatePrivacyButton()
    {
        if (PrivacyButton != null)
            PrivacyButton.SetActive(ConsentInformation.PrivacyOptionsRequirementStatus
                                    == PrivacyOptionsRequirementStatus.Required);
    }

    static void GrantReward()
    {
        Debug.Log("Rewarded ad: reward earned");
        isRewardEarned = true;
        OnAdRewarded?.Invoke();
    }

    // The reward callback can arrive just after the ad closes, so wait before treating the ad as
    // skipped. Realtime, because the game is paused (timeScale 0) while the ad panel is up.
    IEnumerator OfferAdAgainIfNotRewarded()
    {
        yield return new WaitForSecondsRealtime(1f);
        if (!isRewardEarned)
        {
            Debug.Log("Rewarded ad closed before the reward was earned");
            AdPanel.SetActive(true);
        }
    }

    void ShowNoAdPanel()
    {
        AdPanel.SetActive(false);
        NoAdPanel.SetActive(true);
    }

#if UNITY_EDITOR
    // Editor stand-in for a rewarded ad. Like a real one, it only rewards the player for watching
    // until the timer ends; skipping gives no reward.
    IEnumerator ShowEditorTestAd()
    {
        const float adSeconds = 5f;

        var adObject = new GameObject("Editor Test Ad", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = adObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = adObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var background = CreateUIObject<Image>("Background", adObject.transform);
        background.color = new Color(0.1f, 0.1f, 0.1f, 0.95f);
        Stretch(background.rectTransform);

        var message = CreateUIObject<TextMeshProUGUI>("Message", adObject.transform);
        message.fontSize = 60f;
        message.alignment = TextAlignmentOptions.Center;
        Stretch(message.rectTransform);

        var skipImage = CreateUIObject<Image>("Skip", adObject.transform);
        skipImage.color = new Color(1f, 1f, 1f, 0.25f);
        var skipRect = skipImage.rectTransform;
        skipRect.anchorMin = skipRect.anchorMax = skipRect.pivot = Vector2.one;
        skipRect.anchoredPosition = new Vector2(-40f, -40f);
        skipRect.sizeDelta = new Vector2(400f, 110f);
        var skipLabel = CreateUIObject<TextMeshProUGUI>("Label", skipRect);
        skipLabel.text = "Skip (no reward)";
        skipLabel.fontSize = 40f;
        skipLabel.alignment = TextAlignmentOptions.Center;
        Stretch(skipLabel.rectTransform);

        bool skipped = false;
        var skipButton = skipImage.gameObject.AddComponent<Button>();
        skipButton.targetGraphic = skipImage;
        skipButton.onClick.AddListener(() => skipped = true);

        float endTime = Time.realtimeSinceStartup + adSeconds;
        while (!skipped && Time.realtimeSinceStartup < endTime)
        {
            message.text = "Editor test ad\nReward in " + Mathf.CeilToInt(endTime - Time.realtimeSinceStartup) + " s";
            yield return null;
        }

        Destroy(adObject);
        if (!skipped)
            GrantReward();
        yield return OfferAdAgainIfNotRewarded();
    }

    static T CreateUIObject<T>(string name, Transform parent) where T : Component
    {
        var uiObject = new GameObject(name, typeof(RectTransform), typeof(T));
        uiObject.transform.SetParent(parent, false);
        return uiObject.GetComponent<T>();
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
#endif
}
