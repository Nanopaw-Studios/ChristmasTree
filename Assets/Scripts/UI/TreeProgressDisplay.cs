using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree
{
    public class TreeProgressDisplay : MonoBehaviour
    {
        [SerializeField] private TreeProgressTracker progressTracker;
        [SerializeField] private TreePreviewCamera previewCamera;
        [SerializeField] private TMP_Text[] statNameLabels = new TMP_Text[4];
        [SerializeField] private TMP_Text[] statValueLabels = new TMP_Text[4];
        [SerializeField] private RawImage previewRawImage;

        private bool _labelsInitialized;

        private void Awake()
        {
            ResolveMissingReferences();
            InitializeStatLabels();
        }

        private void OnEnable()
        {
            if (progressTracker != null)
                progressTracker.OnProgressChanged += HandleProgressChanged;
        }

        private void OnDisable()
        {
            if (progressTracker != null)
                progressTracker.OnProgressChanged -= HandleProgressChanged;
        }

        private void Start()
        {
            BindPreviewTexture();
            if (progressTracker != null)
                ApplyProgress(progressTracker.CurrentProgress);
        }

        private void Update()
        {
            if (previewRawImage != null && previewRawImage.texture == null && previewCamera != null && previewCamera.PreviewTexture != null)
                BindPreviewTexture();
        }

        private void ResolveMissingReferences()
        {
            if (progressTracker == null)
                progressTracker = FindAnyObjectByType<TreeProgressTracker>();

            if (previewCamera == null)
                previewCamera = FindAnyObjectByType<TreePreviewCamera>();

            Transform statsRoot = transform.Find("Stats");
            if (statsRoot != null)
            {
                for (int i = 0; i < 4 && i < statsRoot.childCount; i++)
                {
                    Transform row = statsRoot.GetChild(i);
                    if (statNameLabels[i] == null)
                        statNameLabels[i] = row.GetComponent<TMP_Text>();

                    if (statValueLabels[i] == null)
                    {
                        Transform progressTf = row.Find("Progress");
                        if (progressTf != null)
                            statValueLabels[i] = progressTf.GetComponent<TMP_Text>();
                    }
                }
            }

            if (previewRawImage == null)
            {
                Transform previewTf = transform.Find("Treeview/PreviewFeed");
                if (previewTf != null)
                    previewRawImage = previewTf.GetComponent<RawImage>();
            }
        }

        private void InitializeStatLabels()
        {
            if (_labelsInitialized)
                return;

            SetNameLabel(0, "BRANCHES");
            SetNameLabel(1, "DECORATIONS");
            SetNameLabel(2, "STAR TOPPER");
            SetNameLabel(3, "COMPLETION");
            _labelsInitialized = true;
        }

        private void BindPreviewTexture()
        {
            if (previewRawImage == null || previewCamera == null || previewCamera.PreviewTexture == null)
                return;

            previewRawImage.texture = previewCamera.PreviewTexture;
            previewRawImage.color = Color.white;
        }

        private void HandleProgressChanged(TreeProgressData data)
        {
            ApplyProgress(data);
        }

        private void ApplyProgress(TreeProgressData data)
        {
            InitializeStatLabels();
            SetValueLabel(0, $"{data.AttachedBranches} / {data.TotalBranchSockets}");
            SetValueLabel(1, $"{data.AttachedDecorations}");
            SetValueLabel(2, data.IsStarPlaced ? "PLACED" : "0 / 1");
            SetValueLabel(3, $"{data.CompletionPercent}%");
        }

        private void SetNameLabel(int index, string text)
        {
            if (statNameLabels != null && index >= 0 && index < statNameLabels.Length && statNameLabels[index] != null)
                statNameLabels[index].text = text;
        }

        private void SetValueLabel(int index, string text)
        {
            if (statValueLabels != null && index >= 0 && index < statValueLabels.Length && statValueLabels[index] != null)
                statValueLabels[index].text = text;
        }
    }
}
