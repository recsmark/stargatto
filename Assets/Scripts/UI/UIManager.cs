using System;
using System.Collections; //needed for music
using TMPro; // needed for TextMeshPro
using UnityEngine;
using UnityEngine.EventSystems; // needed for UI interaction
using UnityEngine.UI; // needed for slider
using UnityEngine.Video;
using UnityEngine.InputSystem;

public enum AppLanguage
{
    Italian,
    English
}

public class UIManager : MonoBehaviour
{
    [Header("Pannelli UI")]
    public GameObject mainMenuPanel;
    public GameObject helpPanel;
    public GameObject creditPanel;
    public GameObject upperGamePanel;
    public GameObject bottomGamePanel;
    public GameObject switchBtn;

    [Header("Schermata di Avvio (WebGL)")]
    public GameObject webStartPanel;

    [Header("Lingua")]
    private AppLanguage currentLanguage = AppLanguage.Italian;

    [Header("Audio")]
    public AudioSource audioPlayer;      
    public AudioClip menuMusic;
    public AudioClip skyMusic;

    [Header("Gestione Video")]
    public VideoPlayer videoPlayer;
    public GameObject videoBackgroundUI;

    [Tooltip("Durata della dissolvenza in secondi")]
    public float fadeDuration = 3.0f;
    public float maxVolume = 0.3f; // max defaut volume, set in Unity scene the real value!

    private Coroutine currentFadeRoutine;

    [Header("Riferimenti Testi da Tradurre")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI pressAnyBtnText;
    public TextMeshProUGUI instructionText;
    public TextMeshProUGUI cmndsText;
    public TextMeshProUGUI escapeText;
    public TextMeshProUGUI versionText;
    public TextMeshProUGUI positionText;

    [Header("Conferma Uscita")]
    public GameObject quitConfirmPanel;
    public float quitConfirmTimeout = 3.0f;
    private float quitConfirmTimer = 0f;

    [Header("Riferimenti Script")]
    public CameraController cameraController;
    public StarGenerator starGenerator;
    public SkyInteractionManager skyIteractionManager;

    [Header("Database")]
    public StarDatabase starDatabase;
    public Slider loadingBar;

    private bool isInMenu = true;
    private bool isHelpOpen = false;
    private TextMeshProUGUI startText;

#if UNITY_WEBGL
    public float touchBlockedUntil = 0f; //disable touch for a moment after entering the game 
    private void BlockTouch()
    {
        const float stopTouchs = 1f;
        touchBlockedUntil = Mathf.Max(touchBlockedUntil, Time.unscaledTime + stopTouchs);
    }
#endif

    public Action<AppLanguage> onChangeLang;

    public string gameVersion
    {
        get
        {
#if DEBUG
            return Application.version + "-DEV";
#elif UNITY_WEBGL
            return Application.version + "-WEB";
#elif EXTENDED_BUILD
            return Application.version + "-MASTER";
#else
            return Application.version;
#endif
        }
    }

    public AppLanguage CurrentLanguage { get => currentLanguage; }

    //Singleton pattern
    public static UIManager Instance { get; private set; }
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return; // Evita che il resto di Awake() giri sul duplicato
        }

        Instance = this;
        ToggleCredits();
    }

    private void OnDestroy()
    {
        // Pulisce il riferimento statico se l'oggetto viene distrutto (es. cambio scena)
        if (Instance == this)
        {
            Instance = null;
        }
    }

    void Start()
    {
        SetLanguageItalian(); // Default language
        versionText.text = "V" + gameVersion + "\n\n" + versionText.text;
#if UNITY_WEBGL
        isInMenu = false;
        cameraController.enabled = false;
        // --- WebGL intro screen to avoid audio block ---
        if (webStartPanel != null)
        {
            webStartPanel.SetActive(true);
        }
#else
        ShowMainMenu();
#endif
    }

    void Update()
    {
        if (loadingBar != null && starDatabase != null && !starDatabase.IsReady)
        {
            loadingBar.value = starDatabase.downloadProgress;
        }
        else if (loadingBar != null && starDatabase != null && starDatabase.IsReady)
        {
            loadingBar.value = 1f;
            if (loadingBar.IsActive())
            {
                startText = webStartPanel.GetComponentInChildren<TextMeshProUGUI>();
                startText.text = "BENVENUTI IN STARGATTO!\n<size=60%> CLICCA OVUNQUE PER AVVIARE";
            }
                
            loadingBar.gameObject.SetActive(false);
        }
#if (UNITY_WEBGL || UNITY_EDITOR)
        if (!isInMenu && !webStartPanel.activeSelf && (!cameraController.enabled && !isHelpOpen))
        {
            ShowMainMenu();
        }
#endif
        if (isInMenu)
        {
            //show the prompt only when DB is ready (1/2)
            if (starDatabase != null && starDatabase.IsReady)
            {
                pressAnyBtnText.gameObject.SetActive(true);
#if EXTENDED_BUILD || UNITY_EDITOR
                if (switchBtn != null) //do not use ?. here
                    switchBtn.SetActive(true);
#endif
            }
        }

        bool anyKeyboardKey = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
#if UNITY_WEBGL
        bool anyTouchTap = Touchscreen.current != null
            && Touchscreen.current.primaryTouch.press.wasPressedThisFrame
            && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject(Touchscreen.current.primaryTouch.touchId.ReadValue()));
#else
        bool anyTouchTap = false;
#endif
        if (isInMenu && (anyKeyboardKey || anyTouchTap))
        {
            if (((anyKeyboardKey && (!Keyboard.current.tabKey.wasPressedThisFrame 
                                 &&  !Keyboard.current.escapeKey.wasPressedThisFrame)))
                 || anyTouchTap)
            {
                if (starDatabase != null && starDatabase.IsReady)
                {
                    //accept the input only when DB is ready (2/2)
                    StartSimulation();
#if UNITY_WEBGL
                    if (anyTouchTap)
                        BlockTouch();
#endif
                    return;
                }
            }
        }

        // 1. ESCAPE KEY management
        if (anyKeyboardKey && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (isInMenu)
            {
                //do nothing
            }
            else if (quitConfirmPanel != null && quitConfirmPanel.activeSelf)
            {
                //2nd ESC press
                QuitApplication();
            }
            else
            {
                // 1st ESC PRESS
                if (quitConfirmPanel != null)
                {
                    quitConfirmPanel.SetActive(true);
                    quitConfirmTimer = quitConfirmTimeout; // set timer
                    ToggleMenu(false);
                }
            }
        }

        // 1.5. ESC timer start
        if (quitConfirmPanel != null && quitConfirmPanel.activeSelf)
        {
            quitConfirmTimer -= Time.deltaTime; 

            if (quitConfirmTimer <= 0f)
            {
                quitConfirmPanel.SetActive(false);
                ToggleMenu(true);
            }
        }

        //Key management
        if (!anyKeyboardKey)
            return;

        if (Keyboard.current.tabKey.wasPressedThisFrame) //Toggle Instructions (TAB)
        {
            if (!isHelpOpen)
                ShowHelp();
            //else
            //    CloseHelp();
        }
        else if (Keyboard.current.iKey.wasPressedThisFrame) //Toggle Light Pollution (I)
        {
            if (!isHelpOpen && !isInMenu)
            {
                if (starGenerator != null)
                {
                    starGenerator.ToggleLightPollution();
                }
            }
        }
        else if (Keyboard.current.hKey.wasPressedThisFrame)
        {
            if (!isHelpOpen && !isInMenu)
            {
                if (starGenerator != null)
                {
                    starGenerator.ToggleLineReveal();
                }
            }
        }
        else if (Keyboard.current.gKey.wasPressedThisFrame)
        {
            if (!isHelpOpen && !isInMenu)
            {
                if (starGenerator != null)
                {
                    starGenerator.GridReveal();
                }
            }
        }
        else if (Keyboard.current.pKey.wasPressedThisFrame)
        {
            if (!isHelpOpen && !isInMenu)
            {
                if (starGenerator != null)
                {
                    starGenerator.HighlightPlanets();
                }
            }
        }
        else if (Keyboard.current.uKey.wasPressedThisFrame)
        {
            if (!isHelpOpen && !isInMenu)
            {
                if (starGenerator != null)
                {
                    starGenerator.UnReveal();
                }
            }
        }
        else if (Keyboard.current.lKey.wasPressedThisFrame)
        {
            if (!isHelpOpen && !isInMenu)
            {
                if (starGenerator != null)
                {
                    starGenerator.ToggleGeometryReveal();
                }
            }
        }
    }

    public void ToggleSimulation(bool simState)
    {
        StartSimulation(simState);
    }

    public void StartSimulation(bool enable = true)
    {
        //in menu
        isInMenu = !enable;
        mainMenuPanel.SetActive(!enable);
        helpPanel.SetActive(false);

        // in game
        cameraController.enabled = enable;
        upperGamePanel.SetActive(enable);
        bottomGamePanel.SetActive(enable);

        if (videoPlayer != null)
        {
            videoPlayer.Stop();
        }

        if (videoBackgroundUI != null)
        {
            videoBackgroundUI.SetActive(!enable); //hide video layer
        }

        // Main phase : stars generation
        if (starGenerator != null)
        {
            starGenerator.GenerateSky();

            // Change soundtrack
            if (audioPlayer != null && skyMusic != null)
            {
                ChangeAudioTrack(skyMusic);
            }
        }
    }

    public void ShowMainMenu()
    {
        if (webStartPanel != null && webStartPanel.activeSelf)
        {
            return; //wait for startScreenPanel to disappear
        }

        isInMenu = true;

        mainMenuPanel.SetActive(true);
        helpPanel.SetActive(false);
        cameraController.enabled = false;

        if (audioPlayer != null && menuMusic != null)
        {
            if (!audioPlayer.isPlaying)
            {
                audioPlayer.volume = 0.0f;
                ChangeAudioTrack(menuMusic);
            }
        }

        // --- Video Settings for WebGL ---
        if (videoPlayer != null)
        {
            if (videoPlayer.isPlaying)
                return; //nothing to do anymore
            // Seth dynamic path from StreamingAssets.           
            string videoName = "star_loop.webm"; //mp4 codec seems not fully compatible with Linux...
            //remember to convert with VP8 with the following
            //ffmpeg - i star_loop.mp4 - c:v libvpx -crf 10 - b:v 2M - c:a libvorbis star_loop.webm
            string videoPath = System.IO.Path.Combine(Application.streamingAssetsPath, videoName);
            videoPath = videoPath.Replace("\\", "/"); // avoid browser problems replacing "\\" with "/"

            videoPlayer.url = videoPath;
            videoPlayer.prepareCompleted += VideoisReady; //subscribe routine to be called at the end of Prepare

            videoPlayer.Prepare(); //launch asynch
        }
    }

    private void VideoisReady(VideoPlayer vp)
    {
        // Play when all is really ready
        vp.Play();

        if (webStartPanel != null)
        {
            webStartPanel.SetActive(false);
        }

        // unsubscribe routine
        vp.prepareCompleted -= VideoisReady;
    }

    public void JumpWebScreenPanel(bool fromMouse)
    {
        if (webStartPanel != null)
        {
           if (loadingBar.gameObject.activeSelf)
            return;
#if UNITY_WEBGL
            webStartPanel.SetActive(false);
            Canvas.ForceUpdateCanvases();
#endif
        }
    }

    public void ShowHelp()
    {
        if (helpPanel == null)
            return;

        isHelpOpen = true;
        helpPanel.SetActive(true);
        cameraController.enabled = false;
    }

    public void CloseHelp()
    {
        if (helpPanel == null)
            return;

        if (!isInMenu) 
            cameraController.enabled = true;
    }

    public void ToggleCredits()
    {
        if (creditPanel == null)
            return;

        TextMeshProUGUI creditText = creditPanel.GetComponentInChildren<TextMeshProUGUI>();
        if (creditText != null)
        {
            // Credit text
            string credits = "STARGATTO v" + gameVersion +
                "\n<size=40%>INTERACTIVE ASTRONOMIC GAME\n" +
                "Find constellations and learn about our sky\n\n" + 
                "CC BY-NC-ND 2026\n" +
                "Programming: Marco R.\n" +
                "Scientific Advisors: Elena S. Ph.D., Marco R.\n\n" +
                "PER AZIMUT AD ASTRA\n\n" + 
                "Menu music: \"Beyond the Gate - Inspired by Stargate\" created by Luis_Humanoide\n" +
                "Background music: \"Space Ambient\"\n created by SolarFlex\n" +
                "Star reference DB: HYG 4.2 from AstroNexus.com \n" +
                "Constellation lines reference: file by Marcus van der Sluys / MarcvdSluys\n";

            creditText.text = credits.ToUpper();
            creditText.alignment = TextAlignmentOptions.Left;
        }
    }

    public void ToggleMenu(bool enable)
    {
        ToggleSimulation(!enable);
    }

    // --- GAME LANGUAGES ---
    public void SetLanguageItalian()
    {
        currentLanguage = AppLanguage.Italian;

        titleText.text = "STARGAT<size=70%>TO\r\n" +
            "<size=40%>G<size=30%>IOCO <size=40%>A<size=30%>STRONOMICO PER " +
            "<size=40%>T<size=30%>ROVARE <size=40%>T<size=30%>UTTI GLI <size=40%>O<size=30%>GGETTI (DEL CIELO)!\n" +
            "<size=30%>ESPLORA. TROVA. ACCHIAPPALI TUTTI!";
#if UNITY_WEBGL
        pressAnyBtnText.text = "PREMI UN TASTO O FAI TAP PER INIZIARE";
#else
        pressAnyBtnText.text = "PREMI UN TASTO PER INIZIARE";
#endif
        instructionText.text = "ISTRUZIONI";
        escapeText.text = "Click per chiudere";
        positionText.text = "POSIZIONE:";

        TMP_Text quitText = quitConfirmPanel.GetComponentInChildren<TMP_Text>();
        if (quitText != null)
        {
            quitText.text = "Chiudere il gioco?\nPremi ancora ESC per confermare";
        }
#if EXTENDED_BUILD || UNITY_EDITOR
        if (switchBtn != null) //do not use ?. here
        {
            TMP_Text switchText = switchBtn.GetComponentInChildren<TMP_Text>();
            if (switchText != null)
            {
                switchText.text = "COSTELLAZIONI 3D";
            }
        }

#endif
        cmndsText.text =
            "Mouse sinistro/destro: scopri/nascondi costellazione\n" +
            "W, A, S, D: Muovi la visuale\n" +
            "Rotella del mouse (click): Trascina la visuale\n" +
            "C, X: Zoom Avanti e Indietro\n" +
            "Rotella del mouse: Zoom Avanti e Indietro\n" +
            "Q, E: Fai scorrere il tempo (Ruota il cielo)\n" +
            "I: Inquinamento luminoso ON/OFF\n" +
            "R: Resetta la vista\n" +
            "G: Griglia Azimutale\n";

        //if (skyIteractionManager != null)
        //    skyIteractionManager.SetCurrentLanguage(currentLanguage);

       onChangeLang.Invoke(currentLanguage);
}

    public void SetLanguageEnglish()
    {
        currentLanguage = AppLanguage.English;

        titleText.text = "STARGAT<size=70%>TO\r\n" +
            "<size=30%>ASTRONOMIC GAME TO FIND (ALMOST) EVERY STAR IN THE SKY\n" +
            "<size=30%>EXPLORE. FIND. GOTTA CATCH'EM ALL!";
#if UNITY_WEBGL
        pressAnyBtnText.text = "PRESS ANY KEY OR TAP TO START";
#else
        pressAnyBtnText.text = "PRESS ANY KEY TO START";
#endif
        instructionText.text = "INSTRUCTIONS";
        escapeText.text = "Click to close";
        positionText.text = "POSITION:";

        TMP_Text quitText = quitConfirmPanel.GetComponentInChildren<TMP_Text>();
        if (quitText != null)
        {
            quitText.text = "Quit the game?\nPress ESC again to confirm";
        }

#if EXTENDED_BUILD || UNITY_EDITOR
        if (switchBtn != null) //do not use ?. here
        {
            TMP_Text switchText = switchBtn.GetComponentInChildren<TMP_Text>();
            if (switchText != null)
            {
                switchText.text = "3D CONSTELLATIONS";
            }
        }
#endif
        cmndsText.text =
            "Left/right click: reveal/hide constellation\n" +
            "W, A, S, D: Move view\n" +
            "Mouse Wheel (click): Drag view\n" +
            "C, X, Mouse Wheel: Zoom In and Out\n" +
            "Q, E: Advance/Rewind time (Rotate sky)\n" +
            "I: Toggle light pollution\n" +
            "R: Reset view\n" +
            "G: Azimuthal grid\n";

        //if (skyIteractionManager != null)
        //    skyIteractionManager.SetCurrentLanguage(currentLanguage);

        onChangeLang.Invoke(currentLanguage);
    }

    // AUDIO

    public void ChangeAudioTrack(AudioClip newClip)
    {
        // check if currently fading
        if (currentFadeRoutine != null)
        {
            StopCoroutine(currentFadeRoutine);
        }

        currentFadeRoutine = StartCoroutine(CrossfadeAudio(newClip));
    }

    private IEnumerator CrossfadeAudio(AudioClip newClip)
    {
        // 1. FADE OUT
        if (audioPlayer.isPlaying)
        {
            while (audioPlayer.volume > 0f)
            {
                audioPlayer.volume -= maxVolume * (Time.deltaTime / fadeDuration);

                yield return null; // Wait next frame to continue the loop!
            }
            audioPlayer.Stop();
        }

        // 2. CHANGE audio source
        audioPlayer.clip = newClip;
        audioPlayer.Play();

        // 3. FADE IN
        while (audioPlayer.volume < maxVolume)
        {
            audioPlayer.volume += maxVolume * (Time.deltaTime / fadeDuration);
            yield return null; // Wait next frame to continue the loop!
        }

        audioPlayer.volume = maxVolume; //Set exact max volume (safe)
    }

    // --- QUIT FUNCTION ---
    public void QuitApplication()
    {
        CustomLogger.Log("Chiusura dell'applicazione...");

        // QUIT .exe file
        Application.Quit();

        // Quit game in Unity editor
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}