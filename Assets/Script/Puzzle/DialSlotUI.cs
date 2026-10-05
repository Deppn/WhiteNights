using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class DialSlotUI : MonoBehaviour
{
    [Header("Komponen UI")]
    [SerializeField]
    private Button upButton;

    [SerializeField]
    private Button downButton;

    [SerializeField]
    private Image symbolImage;

    private List<Sprite> symbolSet;
    private int symbolIndex;
    private Action onChanged;

    public int SymbolIndex => symbolIndex;

    private void Awake()
    {
        if (upButton != null)
        {
            upButton.onClick.AddListener(() => Step(1));
        }

        if (downButton != null)
        {
            downButton.onClick.AddListener(() => Step(-1));
        }
    }

    public void Setup(
        List<Sprite> symbols,
        int startIndex,
        Action changedCallback
    )
    {
        symbolSet = symbols;
        onChanged = changedCallback;
        SetIndex(startIndex, false);
    }

    private void Step(int delta)
    {
        if (symbolSet == null || symbolSet.Count == 0)
        {
            return;
        }

        int next = symbolIndex + delta;
        next = ((next % symbolSet.Count) + symbolSet.Count) % symbolSet.Count;
        SetIndex(next, true);
    }

    private void SetIndex(int index, bool notify)
    {
        symbolIndex = index;

        if (
            symbolImage != null &&
            symbolSet != null &&
            index >= 0 &&
            index < symbolSet.Count
        )
        {
            symbolImage.sprite = symbolSet[index];
        }

        if (notify)
        {
            onChanged?.Invoke();
        }
    }
}
