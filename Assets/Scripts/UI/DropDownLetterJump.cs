using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(TMP_Dropdown))]
public class DropdownLetterJump : MonoBehaviour
{
    // Flag for menu open
    public static bool IsOpen { get; private set; }

    private TMP_Dropdown dropdown;

    void Awake()
    {
        dropdown = GetComponent<TMP_Dropdown>();
    }

    void Update()
    {
        Transform listTransform = transform.Find("Dropdown List");
        IsOpen = listTransform != null;

        if (!IsOpen || string.IsNullOrEmpty(Input.inputString))
            return;

        foreach (char c in Input.inputString)
        {
            if (char.IsLetter(c))
            {
                JumpToLetter(c, listTransform);
                break;
            }
        }
    }

    // Utility function: use keyboard to navigate quickly to the first item with a letter
    private void JumpToLetter(char letter, Transform listTransform)
    {
        string target = letter.ToString();
        int count = dropdown.options.Count;
        int matchIndex = -1;

        for (int i = 0; i < count; i++)
        {
            if (dropdown.options[i].text.StartsWith(target, StringComparison.OrdinalIgnoreCase))
            {
                matchIndex = i;
                break;
            }
        }

        if (matchIndex < 0) return;

        // Scroll the list until match is found
        ScrollRect scrollRect = listTransform.GetComponentInChildren<ScrollRect>();
        if (scrollRect != null && count > 1)
        {
            scrollRect.verticalNormalizedPosition = 1f - ((float)matchIndex / (count - 1));
        }

        // Hilight item
        // GetChild(0) is the template, so +1
        if (scrollRect != null && scrollRect.content != null && matchIndex + 1 < scrollRect.content.childCount)
        {
            GameObject itemObj = scrollRect.content.GetChild(matchIndex + 1).gameObject;
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(itemObj);
            }
        }
    }

    void OnDisable()
    {
        IsOpen = false;
    }
}