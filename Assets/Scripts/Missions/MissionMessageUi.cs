using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Missions
{
    /// <summary>
    /// Aviso do painel de missões (ex.: a instrução final de fuga). O texto vem de quem manda a
    /// mensagem (MainDoorEscape / EscapeDoorManager); título e ícone ficam no próprio prefab,
    /// para o aviso ter a mesma cara de um item de missão (MissionInstructions).
    /// </summary>
    public class MissionMessageUi : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI messageText;

        [Header("Opcional: mesmo visual do MissionInstructions")]
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private Image iconImage;

        [Tooltip("Título mostrado acima do texto do aviso.")]
        [SerializeField] private string title;

        [Tooltip("Ícone mostrado ao lado do título.")]
        [SerializeField] private Sprite icon;

        public void Setup(string message)
        {
            messageText.text = message;

            if (titleText != null) titleText.text = title;
            if (iconImage != null && icon != null) iconImage.sprite = icon;
        }

    }
}
