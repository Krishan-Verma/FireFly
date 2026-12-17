using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using UnityEngine.Audio;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public GameObject []Obsticals;
    public GameObject []extras;
    public GameObject []lives;
    public GameObject [] Enemies;
    public GameObject newlive;
    public GameObject magnet;
    public GameObject sheild;
    public GameObject score2x;
    public GameObject coin2x;
    public GameObject SpawnPos;
    public GameObject SpawnPosFront;
    public GameObject GamePanel;
    public GameObject PausePanel;
    public GameObject AdPanel;
    public GameObject EndPanel;
    public GameObject highScoreText;
    public GameObject Coins;
    public GameObject []Players;
    public GameObject score2xSlider;
    public GameObject coin2xSlider;
    public GameObject MagnetSlider;
    public GameObject PlayerObj;
    public TMP_Text score;
    public TMP_Text finalScore;
    public TMP_Text coinCountText;
    public TMP_Text finalCoinCount;
    public TMP_Text godModeText;


    public AudioSource audioSource;
    public AudioMixer audioMixer;
    public AudioClip gameOverClip;
    public AudioClip scoreClip;
    public AudioClip highScoreClip;
    public AudioClip PlayerChange;

    public Button soundBtn;
    public Sprite soundSprite;
    public Sprite offSound;

    public PlayerManager player;

    int heartbeat = 6;
    float lastInvisibleTime;
    float invisiblityTime;
    float runTime;
    Canvas gameCanvas;

    public int live;
    public int scoreCount = 0;
    public int coinCount = 0;
    int index = 0;

    public int scoreIncrement=1;
    public int coinIncrement = 1;
    [Tooltip("Set by the game while it runs: the current scroll velocity in screen pixels per second (negative is leftwards).")]
    public float speed = -200;

    // Tuning values are in reference units: pixels on the Canvas Scaler's 1500 x 1000 reference screen.
    // Scale converts them to the real screen, so the game plays the same on every screen size and shape.
    [Header("Difficulty (reference units)")]
    [Tooltip("Scroll speed when a run starts.")]
    public float startSpeed = 300f;
    [Tooltip("Scroll speed once the difficulty ramp is complete.")]
    public float maxSpeed = 700f;
    [Tooltip("Seconds of play to go from the start difficulty to the max difficulty.")]
    public float rampDuration = 150f;
    [Tooltip("Distance between obstacles when a run starts.")]
    public float startObstacleGap = 1200f;
    [Tooltip("Distance between obstacles at max difficulty.")]
    public float minObstacleGap = 900f;

    [Header("Plane (reference units)")]
    [Tooltip("Upward speed each tap gives the plane.")]
    public float jumpSpeed = 265f;
    [Tooltip("How fast the plane's fall speeds up, per second.")]
    public float gravity = 235f;
    [Tooltip("Fastest the plane can fall.")]
    public float maxFallSpeed = 400f;
    [Tooltip("Seconds a tap takes to swing the plane from its fastest fall into a full climb. 0 flips it instantly.")]
    public float pullUpTime = 0.1f;

    const float extrasGap = 300f;

    // Screen pixels per reference unit, matching how the canvas scales the game's sprites.
    public static float Scale { get; private set; } = 1f;

    // 0 when a run starts, rising to 1 after rampDuration seconds of play.
    float Difficulty => Mathf.Clamp01(runTime / rampDuration);
    // Current scroll speed in reference units per second.
    float CurrentSpeed => Mathf.Lerp(startSpeed, maxSpeed, Difficulty);
    public bool GodMode = false;
    public bool IsDead = false;
    private bool Spawning=true;
    public bool magnetEnabled = false;
    public int activePlayerIndex;
    GameObject gameObject1;

    Vector2 PowerUpPos;

    private void Awake()
    {
        // Set first: the player and power-ups created below read it.
        Instance = this;
        Canvas canvas = SpawnPos.GetComponentInParent<Canvas>();
        gameCanvas = canvas != null ? canvas.rootCanvas : null;
        PowerUpPos=new Vector2(-365f,345f);
        PlayerObj=Instantiate(Players[PlayerPrefs.GetInt("PlayerNo", 0)], SpawnPos.transform, false);
        scoreCount = 0;
        audioSource = GetComponent<AudioSource>();
        invisiblityTime = 3f;
        AddPlayerAbility(PlayerPrefs.GetInt("PlayerNo", 0));

    }

    private void OnEnable()
    {

        ISScript.OnAdRewarded += PlayerRevive;
        

    }

    public void AddPlayerAbility(int i)
    {   
        activePlayerIndex= i;
        
        if(gameObject1!=null)
        {   
            Destroy(gameObject1);
        }

        switch (i)
        {
            case 0: break;

            case 1: 
                    scoreIncrement = 2;
                    gameObject1 = Instantiate(score2x, SpawnPos.transform);
                    gameObject1.GetComponent<RectTransform>().localPosition= PowerUpPos;
                    break;

            case 2:
                    coinIncrement = 2;
                    gameObject1 = Instantiate(coin2x, SpawnPos.transform);
                    gameObject1.GetComponent<RectTransform>().localPosition = PowerUpPos;
                    break;

            case 3: magnetEnabled = true;
                    gameObject1 = Instantiate(magnet, SpawnPos.transform);
                    gameObject1.GetComponent<RectTransform>().localPosition = PowerUpPos;
                    break;
            
            case 4: GodMode = true;
                    gameObject1 = Instantiate(sheild, SpawnPos.transform);
                    gameObject1.GetComponent<Collider2D>().enabled = false;
                    gameObject1.transform.SetParent(PlayerObj.transform, false);
                    gameObject1.GetComponent<RectTransform>().localPosition = new Vector2(0, 0);
                    gameObject1.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                    break;


            default: break;

        }
    }



    private void OnDisable()
    {
        ISScript.OnAdRewarded -= PlayerRevive;
        
    }

    void Start()
    {
        Music();
        UpdateSpeed();

        // Obstacles and scenery are spaced by distance, so they keep their spacing as the speed rises;
        // obstacles also bunch up as the difficulty ramps.
        StartCoroutine(SpawnRepeatedly(GenerateObstical, 1f,
            () => Mathf.Lerp(startObstacleGap, minObstacleGap, Difficulty) * Random.Range(0.85f, 1.15f) / CurrentSpeed));
        StartCoroutine(SpawnRepeatedly(GenerateExtras, 0f, () => extrasGap / CurrentSpeed));
        StartCoroutine(SpawnRepeatedly(GenerateCoins, 1f, () => 5f));
        StartCoroutine(SpawnRepeatedly(GenerateEnemies, 30f, () => Random.Range(45f, 75f)));
        StartCoroutine(SpawnRepeatedly(GenerateRandomPowerUps, 10f, () => Random.Range(25f, 40f)));
    }

    void UpdateSpeed()
    {
        if (gameCanvas != null)
            Scale = gameCanvas.scaleFactor;
        speed = -CurrentSpeed * Scale;
    }

    private void Update()
    {

        score.text = scoreCount.ToString();
        coinCountText.text = coinCount.ToString();

        if (scoreCount > 100000)
        { SceneManager.LoadScene(2); }
    }

    private void FixedUpdate()
    {
        if (!IsDead)
        {
            scoreCount += scoreIncrement;
            // Difficulty follows time played, not score, so score boosts don't change it.
            runTime += Time.fixedDeltaTime;
        }
        UpdateSpeed();

        if(score2xSlider.GetComponent<Slider>().value>0) {
            
            score2xSlider.GetComponent<Slider>().value -=Time.deltaTime;
        }

        if (coin2xSlider.GetComponent<Slider>().value > 0)
        {

            coin2xSlider.GetComponent<Slider>().value -= Time.deltaTime;
        }

        if (MagnetSlider.GetComponent<Slider>().value > 0)
        {

            MagnetSlider.GetComponent<Slider>().value -= Time.deltaTime;
        }
        


    }

    // Spawns a prefab that scrolls left at speedFactor times the current scroll speed.
    void Launch(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent, float speedFactor = 1f)
    {
        GameObject spawned = Instantiate(prefab, position, rotation, parent);
        // Smooths movement between physics steps, including the coins inside a coin group.
        foreach (Rigidbody2D child in spawned.GetComponentsInChildren<Rigidbody2D>())
            child.interpolation = RigidbodyInterpolation2D.Interpolate;
        // A coin group has no body of its own: each coin sets its own speed (CoinManager).
        Rigidbody2D body = spawned.GetComponent<Rigidbody2D>();
        if (body != null)
            body.linearVelocity = new Vector2(speed * speedFactor, 0f);
    }

    // A random point in the middle band of the screen, from minX (a fraction of the width) to the right edge.
    static Vector3 RandomPickupPosition(float minX)
    {
        return new Vector3(Random.Range(Screen.width * minX, Screen.width), Random.Range(Screen.height / 4f, Screen.height / 1.5f), 0f);
    }

    void GenerateObstical()
    {
        int randIndex = Random.Range(0, Obsticals.Length);
        float obsHeight = (randIndex < 9) ? Screen.height / 6f : Screen.height/1.5f;
        Launch(Obsticals[randIndex], new Vector3(Screen.width, obsHeight, 0f), Obsticals[randIndex].transform.rotation, SpawnPos.transform);
    }

    void GenerateEnemies()
    {
        float obsHeight = Screen.height / 1.5f;
        Launch(Enemies[index], new Vector3(Screen.width, obsHeight, 0f), Enemies[index].transform.rotation, SpawnPos.transform);
        index = (index + 1) % Enemies.Length;
    }

    void GenerateExtras()
    {
        int randIndex = Random.Range(0, extras.Length);
        Launch(extras[randIndex], new Vector3(Screen.width - 50f, Screen.height / 8f, 0f), Quaternion.identity, SpawnPosFront.transform);
    }

    void GenerateCoins()
    {
        Launch(Coins, RandomPickupPosition(0.5f), Quaternion.identity, SpawnPosFront.transform);
    }

    void GenerateNewLife()
    {
        Launch(newlive, RandomPickupPosition(1f / 1.5f), Quaternion.identity, SpawnPos.transform, 0.5f);
    }

    void GenerateMagnet()
    {
        Launch(magnet, RandomPickupPosition(1f / 1.5f), Quaternion.identity, SpawnPos.transform, 0.5f);
    }

    void GenerateSheild()
    {
        Launch(sheild, RandomPickupPosition(1f / 1.5f), Quaternion.identity, SpawnPos.transform, 0.5f);
    }

    void GenerateScore2x()
    {
        Launch(score2x, RandomPickupPosition(0.5f), Quaternion.identity, SpawnPosFront.transform, 0.5f);
    }

    void GenerateCoin2x()
    {
        Launch(coin2x, RandomPickupPosition(0.5f), Quaternion.identity, SpawnPosFront.transform, 0.5f);
    }

    private void GenerateRandomPowerUps()
    {
        int randInt = Random.Range(0, 5); 

        switch(randInt)
        {
            case 0: GenerateScore2x(); break;
            case 1: GenerateCoin2x(); break;
            case 2: GenerateMagnet(); break;
            case 3: GenerateSheild(); break;
            case 4: GenerateNewLife(); break;


        }
    }
    public void Restart()
    {
        Time.timeScale = 1f;
        EndPanel.SetActive(false);
        GamePanel.SetActive(true);
        scoreCount = 0;
        audioMixer.SetFloat("MasterVolume", 10f);
        SceneManager.LoadScene(1);
    }

    public void Menu()
    {
        Time.timeScale = 1f;
        EndPanel.SetActive(false);
        GamePanel.SetActive(true);
        audioMixer.SetFloat("MasterVolume", 10f);
        SceneManager.LoadScene(0);
             
    }

    public void Pause()
    {
        Time.timeScale = 0f;
        PausePanel.SetActive(true);
    }

    public void Resume()
    {
        Time.timeScale = 1f;
        PausePanel.SetActive(false);
    }

    public void EndGame()
    {
        StopSpawning();
        EndPowerUpSliders();
        UpdateCoins();
        UpdateFinalScore();
        Invoke(nameof(HighScore), 4f);
        
        GamePanel.SetActive(false);
        EndPanel.SetActive(true);

        GameObject[] obsticals = GameObject.FindGameObjectsWithTag("Obstical");
        foreach(GameObject obstical in obsticals)
        Destroy(obstical);

        GameObject[] coins = GameObject.FindGameObjectsWithTag("Coins");
        foreach (GameObject coin in coins)
        Destroy(coin);

        Destroy(GameObject.FindGameObjectWithTag("Live"));


    }

    public void ShowAdPanel(PlayerManager player)
    {
        Time.timeScale = 0f;
        AdPanel.SetActive(true);
        this.player = player;
        
    }

    public void Music()
    {

        if (PlayerPrefs.GetString("BackGroundMusic") == "ON")
        {
            audioSource.Play();
        }
        else 
        {
            audioSource.Stop();
        }
    }

    public void HighScore()
    {
        if (int.Parse(finalScore.text)>int.Parse(PlayerPrefs.GetString("HighScore", "0")))
        {
            PlayerPrefs.SetString("HighScore", string.Format("{0:D6}",scoreCount));
            audioSource.PlayOneShot(highScoreClip);
            highScoreText.SetActive(true);
        }
    }

    public void UpdateCoins()
    {
        int coinsTotal = int.Parse(PlayerPrefs.GetString("Coins", "0"))+coinCount;
        
        PlayerPrefs.SetString("Coins",string.Format("{0:D6}", coinsTotal));
      
    }
    
    // Hidden test switch: tapping the life icon 7 times toggles invincibility. Development builds only,
    // so players can't find it.
    public void EnterGodMode()
    {
        if (!Debug.isDebugBuild)
            return;

        heartbeat--;
        if(heartbeat<0)
        {
            godModeText.gameObject.SetActive(true);
            Invoke("ChangeMode",1f);
            heartbeat = 6;
        }
    }

    private void ChangeMode()
    {

        if (GodMode)
            godModeText.text = "God Mode Activated";
        else
            godModeText.text = "God Mode Deactivated";

        GodMode = !GodMode;


        godModeText.gameObject.SetActive(false);
    }

    void UpdateFinalScore()
    {
        
        audioSource.PlayOneShot(scoreClip);
        StartCoroutine(UpdateScore(coinCount, finalCoinCount));
        StartCoroutine(UpdateScore(scoreCount, finalScore));
       
             
    }

    IEnumerator UpdateScore(int value,TMP_Text text)
    {
        int i = (value>125)?value-125:0;
        while(i<=value)
        {
            text.text= i.ToString();
            yield return null;
            i++;
            
        }
        
    }

    
    public void Sounds()
    {
       audioMixer.GetFloat("MasterVolume", out float vol);
       if(vol==10f)
        {
            audioMixer.SetFloat("MasterVolume", -60f);
            soundBtn.image.sprite = offSound;

        }
       else
        {
            soundBtn.image.sprite = soundSprite;
            audioMixer.SetFloat("MasterVolume", 10f);
        }

    }

    private void PlayerRevive()
    {
        Invisible(player);
        player.transform.position = new Vector3(player.transform.position.x, Screen.height / 2f, 0f);
        // Resume from level flight instead of the dive that ended the run.
        player.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
        Time.timeScale = 1;

    }


    private void RewardedVideoOnAdUnavailable()
    {
        ObsticalManager.Instance.End(player);

    }

    public void CallEnd()
    {
        ObsticalManager.Instance.End(player);
    }

    public bool Invisible(PlayerManager player)
    {

        if (lastInvisibleTime + invisiblityTime < Time.time)
        {
            lastInvisibleTime = Time.time;
            player.animator.SetTrigger("IsInvisible");
            return false;
        }
        else
        {

            return true;
        }
       
    }

    IEnumerator SpawnRepeatedly(System.Action spawn, float firstDelay, System.Func<float> nextDelay)
    {
        yield return new WaitForSeconds(firstDelay);

        while (Spawning)
        {
            spawn();
            yield return new WaitForSeconds(nextDelay());
        }
    }

    void StopSpawning()
    {
        Spawning = false;
        StopAllCoroutines();
    }


    public float UpdatePowerUpsDuration(int powerUpIndex)
    {
      int starCount = PlayerPrefs.GetInt("Item" + powerUpIndex + "StarCount", 0);
      float duration;

      switch(starCount)
      {
            case 0: duration = 10f; break;
            case 1: duration = 15f; break;
            case 2: duration = 20f; break;
            case 3: duration = 25f; break;

            default: duration = 10f; break;
      }

     return duration;

    }

    void EndPowerUpSliders()
    {
        coin2xSlider.SetActive(false);
        score2xSlider.SetActive(false);
        MagnetSlider.SetActive(false);
        
    }

}

