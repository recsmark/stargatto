using UnityEngine;
using CmdMapper;

public class TooltipManager : MonoBehaviour
{
    [Header("Panels")]
    public StarPanel mainPanel;
    public StarPanel secondPanel;
    private const byte fontSize = 24;

    public void enable(bool enable, byte index, ScreenSide side = ScreenSide.None)
    {
        if (index == 0)
        {
            mainPanel.gameObject.SetActive(enable);
            mainPanel.overrideSide(side);
        }
            
        if (index == 1)
        {
            secondPanel.gameObject.SetActive(enable);
            mainPanel.overrideSide(side);
        }            
    }

    public void setText(string text, byte index, ScreenSide side = ScreenSide.None)
    {
        if (mainPanel != null && index == 0)
        {
#if UNITY_WEBGL
            mainPanel.label.text = side == ScreenSide.None 
                                   ? text.Replace(" ", "\n").Replace("_", " ") 
                                   : text.Replace("\r\n", " ").Replace("\n", " ").Replace("_", " ");
#else
            mainPanel.label.text = text.Replace(" ", "\n").Replace("_", " ");
#endif
        }


        if (secondPanel != null && index == 1)
        {
#if UNITY_WEBGL
            secondPanel.label.text = side == ScreenSide.None
                                   ? text.Replace(" ", "\n").Replace("_", " ") 
                                   : text.Replace("\r\n", " ").Replace("\n", " ").Replace("_", " ");
#else
            secondPanel.label.text = text.Replace(" ", "\n").Replace("_", " ");
#endif
        }
    }

    public void setFontSize(bool isConstellation, ScreenSide side = ScreenSide.None)
    {
        float targetFontSize = fontSize;
#if UNITY_WEBGL
        if (side != ScreenSide.None)
            targetFontSize = fontSize * 1.5f;
#endif

        if (isConstellation)
        {
            mainPanel.label.fontSize = targetFontSize * 1.5f;
            return;
        }
        else
        {
#if !DEBUG
            mainPanel.label.fontSize = targetFontSize*0.8f; //to have _id in the name
#else
            mainPanel.label.fontSize = targetFontSize;
#endif
        }

        secondPanel.label.fontSize = mainPanel.label.fontSize;
    }

    private void Start()
    {
        mainPanel.label.fontSize = fontSize;
        secondPanel.label.fontSize = fontSize;
        mainPanel.gameObject.SetActive(false);
        secondPanel.gameObject.SetActive(false);
    }

    void Update()
    {
        if (mainPanel != null && mainPanel.gameObject.activeInHierarchy)
        {
            mainPanel.setMainPosition();
        }

        if (secondPanel != null && secondPanel.gameObject.activeInHierarchy)
        {
            secondPanel.setSecondaryPosition();
        }
    }
}
