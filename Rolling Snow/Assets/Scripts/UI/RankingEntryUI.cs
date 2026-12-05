using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RankingEntryUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI rankLabel;
    [SerializeField] private TextMeshProUGUI nameLabel;
    [SerializeField] private TextMeshProUGUI scoreLabel;
    [SerializeField] private Image highlightImage;
    [SerializeField] private Color highlightColor = new Color(1f, 0.9f, 0.4f, 0.25f);
    
    [Header("Reward Images")]
    [SerializeField] private Image rewardImage;
    [SerializeField] private Sprite rewardImageRank1;
    [SerializeField] private Sprite rewardImageRank2;
    [SerializeField] private Sprite rewardImageRank3;

    public void SetEntry(int rank, string nickname, int score, bool highlight)
    {
        if (rankLabel != null)
            rankLabel.text = rank > 0 ? rank.ToString() : "-";
        if (nameLabel != null)
            nameLabel.text = string.IsNullOrEmpty(nickname) ? "-" : nickname;
        if (scoreLabel != null)
            scoreLabel.text = score.ToString();

        if (highlightImage != null)
        {
            highlightImage.gameObject.SetActive(highlight);
            if (highlight)
                highlightImage.color = highlightColor;
        }
        
        // Weekly prizes are described by the live schedule, not the old daily 300/200/100 gold art.
        if (rewardImage != null) rewardImage.gameObject.SetActive(false);
    }

    void ShowRewardImageForRank(int rank)
    {
        if (rewardImage == null)
            return;

        Sprite spriteToShow = null;
        switch (rank)
        {
            case 1:
                spriteToShow = rewardImageRank1;
                break;
            case 2:
                spriteToShow = rewardImageRank2;
                break;
            case 3:
                spriteToShow = rewardImageRank3;
                break;
        }

        if (spriteToShow != null)
        {
            rewardImage.sprite = spriteToShow;
            rewardImage.gameObject.SetActive(true);
        }
        else
        {
            rewardImage.gameObject.SetActive(false);
        }
    }
}
