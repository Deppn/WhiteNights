using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public class IlluminationSpellController : MonoBehaviour
{
    [Header("Syarat Membuka Sihir")]
    [Tooltip("Item hadiah setelah puzzle penerangan selesai.")]
    [SerializeField]
    private InventoryItemData illuminationSpellItem;

    [Tooltip("ID harus unik. Contoh: IlluminationSpell.")]
    [SerializeField]
    private string abilityId = "IlluminationSpell";

    [Header("Cahaya MC")]
    [SerializeField]
    private Light illuminationLight;

    [Tooltip("VFX tambahan di sekitar MC. Boleh kosong.")]
    [SerializeField]
    private GameObject illuminationVisual;

    [Header("Kontrol")]
    [SerializeField]
    private KeyCode legacyToggleKey = KeyCode.L;

    [SerializeField]
    private bool turnOnImmediatelyWhenUnlocked = true;

    [SerializeField]
    private bool saveLightOnOffState = true;

    [Header("Pesan")]
    [SerializeField]
    private string unlockedMessage =
        "Sihir penerangan terbuka. Tekan L untuk menyalakan atau mematikannya.";

    private bool isUnlocked;
    private bool lightIsOn;

    private string UnlockKey =>
        "UnlockedAbility_" + GetFinalAbilityId();

    private string ActiveKey =>
        "ActiveAbility_" + GetFinalAbilityId();

    public bool IsUnlocked => isUnlocked;
    public bool LightIsOn => lightIsOn;

    private void Awake()
    {
        isUnlocked = PlayerPrefs.GetInt(UnlockKey, 0) == 1;

        bool shouldBeOn =
            isUnlocked &&
            saveLightOnOffState &&
            PlayerPrefs.GetInt(ActiveKey, 0) == 1;

        ApplyLightState(shouldBeOn, false);
    }

    private void Update()
    {
        bool hasRewardItem =
            illuminationSpellItem != null &&
            InventoryManager.Instance != null &&
            InventoryManager.Instance.HasItem(
                illuminationSpellItem,
                1
            );

        /*
         * Penting untuk New Game: jika PlayerPrefs sudah dihapus dan
         * inventory kosong, state runtime lama ikut dibersihkan.
         */
        if (
            isUnlocked &&
            PlayerPrefs.GetInt(UnlockKey, 0) == 0 &&
            !hasRewardItem
        )
        {
            isUnlocked = false;
            ApplyLightState(false, false);
        }

        if (!isUnlocked && hasRewardItem)
        {
            UnlockSpell();
        }

        if (isUnlocked && TogglePressedThisFrame())
        {
            ApplyLightState(!lightIsOn, true);
        }
    }

    public void UnlockSpell()
    {
        if (isUnlocked)
        {
            return;
        }

        isUnlocked = true;

        PlayerPrefs.SetInt(UnlockKey, 1);
        PlayerPrefs.Save();

        ApplyLightState(
            turnOnImmediatelyWhenUnlocked,
            true
        );

        if (!string.IsNullOrWhiteSpace(unlockedMessage))
        {
            if (GameHUD.Instance != null)
            {
                GameHUD.Instance.ShowNotification(unlockedMessage);
            }
            else
            {
                Debug.Log(unlockedMessage, this);
            }
        }
    }

    public void TurnOn()
    {
        if (isUnlocked)
        {
            ApplyLightState(true, true);
        }
    }

    public void TurnOff()
    {
        ApplyLightState(false, true);
    }

    public void ToggleLight()
    {
        if (isUnlocked)
        {
            ApplyLightState(!lightIsOn, true);
        }
    }

    private void ApplyLightState(bool active, bool save)
    {
        lightIsOn = isUnlocked && active;

        if (illuminationLight != null)
        {
            illuminationLight.enabled = lightIsOn;
        }

        if (illuminationVisual != null)
        {
            illuminationVisual.SetActive(lightIsOn);
        }

        if (save && saveLightOnOffState)
        {
            PlayerPrefs.SetInt(ActiveKey, lightIsOn ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    private bool TogglePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (
            Keyboard.current != null &&
            Keyboard.current.lKey.wasPressedThisFrame
        )
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(legacyToggleKey))
        {
            return true;
        }
#endif

        return false;
    }

    private string GetFinalAbilityId()
    {
        return string.IsNullOrWhiteSpace(abilityId)
            ? "IlluminationSpell"
            : abilityId.Trim();
    }

    [ContextMenu("Reset Sihir Penerangan")]
    public void ResetSpellForTesting()
    {
        PlayerPrefs.DeleteKey(UnlockKey);
        PlayerPrefs.DeleteKey(ActiveKey);
        PlayerPrefs.Save();

        isUnlocked = false;
        ApplyLightState(false, false);
    }
}
