using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class QTEManager : MonoBehaviour
{
    [Header("Prefabs & UI")]
    public GameObject arrowPrefab;      // prefab yang punya QTEArrowUI component
    public Transform arrowParent;       // tempat panah (Horizontal Layout Group direkomendasikan)
    public GameObject qtePanel;         // panel background (aktifkan saat QTE)
    public Text resultText;             // teks hasil sementara (optional)

    [Header("Settings")]
    public int defaultQteLength = 4;
    public float resultShowTime = 0.8f;

    [Tooltip(
        "Batas waktu menyelesaikan seluruh urutan, dalam detik. QTE " +
        "memang dirancang berbatas waktu (proposal subbab 2.2.8) -- " +
        "tanpa batas ini giliran pemain bisa menggantung selamanya " +
        "kalau tidak ada tombol yang ditekan. Isi 0 untuk tanpa batas."
    )]
    [Min(0f)]
    public float timeLimit = 3.5f;

    [Tooltip(
        "Opsional. Image dengan Image Type = Filled -- menyusut mengikuti " +
        "sisa waktu."
    )]
    public Image timerFill;

    private List<QTEArrowUI> arrows = new List<QTEArrowUI>();
    private int currentIndex = 0;
    private bool active = false;
    private int successCount = 0;
    private float remainingTime;

    // Start QTE dari jumlah panjang tertentu (dipanggil oleh skill)
    public void StartQTE(int length)
    {
        ClearImmediate();

        int qteLength = Mathf.Max(1, length);
        qtePanel.SetActive(true);
        var panelRect = qtePanel.GetComponent<RectTransform>();
        if (panelRect != null)
        {
            panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = new Vector2(0f, -100f);
            panelRect.SetAsLastSibling();
        }

        arrows = new List<QTEArrowUI>();
        currentIndex = 0;
        successCount = 0;
        active = true;
        remainingTime = timeLimit;

        if (timerFill != null)
        {
            timerFill.gameObject.SetActive(timeLimit > 0f);
            timerFill.fillAmount = 1f;
        }

        // instantiate arrows
        for (int i = 0; i < qteLength; i++)
        {
            GameObject obj = Instantiate(arrowPrefab, arrowParent);
            QTEArrowUI arrowUI = obj.GetComponent<QTEArrowUI>();
            if (arrowUI == null)
            {
                Debug.LogError("Arrow prefab missing QTEArrowUI component!");
                Destroy(obj);
                continue;
            }

            int dir = Random.Range(0, 4); // 0 up, 1 down, 2 left, 3 right
            arrowUI.SetDirection(dir);
            arrows.Add(arrowUI);
        }

        // Optional: fokus ke first arrow visual highlight
        HighlightCurrent();
    }

    void Update()
    {
        if (!active) return;
        if (arrows == null || arrows.Count == 0) return;
        if (currentIndex >= arrows.Count) return;

        // Waktu habis dihitung sebagai gagal: skill tidak menghasilkan
        // efek dan giliran itu terbuang.
        if (timeLimit > 0f)
        {
            remainingTime -= Time.deltaTime;

            if (timerFill != null)
            {
                timerFill.fillAmount =
                    Mathf.Clamp01(remainingTime / timeLimit);
            }

            if (remainingTime <= 0f)
            {
                arrows[currentIndex].Fail();
                StartCoroutine(FinishQTERoutine(false, successCount));
                return;
            }
        }

        int inputDir = GetInput();
        if (inputDir == -1) return;

        // cek jawaban
        QTEArrowUI currentArrow = arrows[currentIndex];

        if (currentArrow.direction == inputDir)
        {
            // benar
            successCount++;
            currentArrow.Success();
            currentIndex++;

            if (currentIndex >= arrows.Count)
            {
                StartCoroutine(FinishQTERoutine(true, successCount));
            }
            else
            {
                HighlightCurrent();
            }
        }
        else
        {
            // salah -> tamat
            currentArrow.Fail();
            StartCoroutine(FinishQTERoutine(false, successCount));
        }
    }

    int GetInput()
    {
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) return 0;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) return 1;
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) return 2;
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) return 3;
        return -1;
    }

    IEnumerator FinishQTERoutine(bool success, int successCount)
    {
        active = false;

        // tampilkan teks hasil singkat
        if (resultText != null)
        {
            if (success)
                resultText.text = $"Success: {successCount}/{arrows.Count}!";
            else
                resultText.text = $"Failed: {successCount}/{arrows.Count}";
            resultText.gameObject.SetActive(true);
        }

        // kirim hasil ke BattleManager agar menghitung damage
        if (BattleManager.instance != null)
        {
            BattleManager.instance.OnQTEResult(success, successCount);
        }
        else
        {
            Debug.LogWarning("BattleManager.instance is null — hasil QTE tidak dikirim.");
        }

        // tunggu sebentar untuk tampilkan hasil lalu clear
        yield return new WaitForSeconds(resultShowTime);

        ClearImmediate();
    }

    void HighlightCurrent()
    {
        for (int i = 0; i < arrows.Count; i++)
        {
            arrows[i].SetHighlight(i == currentIndex);
        }
    }

    // segera bersihkan UI QTE
    void ClearImmediate()
    {
        active = false;
        currentIndex = 0;
        successCount = 0;

        if (resultText != null)
        {
            resultText.gameObject.SetActive(false);
            resultText.text = "";
        }

        if (arrows != null)
        {
            foreach (var a in arrows)
            {
                if (a != null) Destroy(a.gameObject);
            }
            arrows.Clear();
        }

        if (qtePanel != null) qtePanel.SetActive(false);
    }
}