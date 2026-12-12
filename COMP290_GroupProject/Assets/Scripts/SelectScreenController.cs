using UnityEngine;
using UnityEngine.EventSystems;

public class SelectScreenController : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private GameObject stageText;
    [SerializeField] private GameObject stageImage;

    void Start()
    {
        stageText.SetActive(false);
        stageImage.SetActive(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        stageText.SetActive(true);
        stageImage.SetActive(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        stageText.SetActive(false);
        stageImage.SetActive(false);
    }
}
