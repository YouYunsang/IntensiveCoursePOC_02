using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// ViewModel 상태만 표시하고 버튼/Slider 입력만 전달하는 Runtime uGUI View입니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapPocView : MonoBehaviour
    {
        private const float LEFT_PANEL_WIDTH = 330f;
        private const float RIGHT_PANEL_WIDTH = 410f;
        private const float PANEL_MARGIN = 14f;
        private const float ELEMENT_HEIGHT = 30f;
        private const float ELEMENT_SPACING = 6f;
        private const int BASE_FONT_SIZE = 16;
        private const int TITLE_FONT_SIZE = 20;
        private const int SMALL_FONT_SIZE = 14;

        private static readonly Color PanelColor = new Color(0.08f, 0.08f, 0.08f, 0.92f);
        private static readonly Color ButtonColor = new Color(0.78f, 0.77f, 0.71f, 0.96f);
        private static readonly Color ButtonTextColor = new Color(0.08f, 0.08f, 0.08f, 1f);
        private static readonly Color PrimaryTextColor = new Color(0.94f, 0.93f, 0.87f, 1f);
        private static readonly Color MutedTextColor = new Color(0.76f, 0.75f, 0.7f, 1f);

        private MapPocViewModel _viewModel;
        private Font _font;
        private Text _modeText;
        private Text _rotationText;
        private Text _selectedText;
        private Text _gridSizeText;
        private Text _statusText;
        private Text _timeText;
        private Text _clueText;
        private Text _snapshotText;
        private Slider _timeSlider;
        private Button _undoButton;
        private Button _redoButton;
        private Button _saveSnapshotButton;
        private Button _deleteSnapshotButton;
        private Text _stageText;
        private Text _stageObjectiveText;
        private readonly StringBuilder _clueBuilder = new StringBuilder(2048);

        /// <summary>
        /// ViewModel을 연결하고 POC에 필요한 모든 UI를 런타임에 구성합니다.
        /// </summary>
        public void Initialize(MapPocViewModel viewModel)
        {
            _viewModel = viewModel;
            _font = LoadRuntimeFont();
            BuildCanvas();
            BuildLeftPanel();
            BuildRightPanel();
            BuildTopTimePanel();
            BuildBottomStatusPanel();
            _viewModel.StateChanged += Refresh;
            Refresh();
        }


        /// <summary>
        /// Unity 6 기본 런타임 Font를 우선 사용하고 플랫폼에서 찾지 못하면 Arial 동적 Font로 보완합니다.
        /// </summary>
        private static Font LoadRuntimeFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (font != null)
                return font;

            return Font.CreateDynamicFontFromOSFont("Arial", BASE_FONT_SIZE);
        }

        /// <summary>
        /// ViewModel 상태 변경 이벤트를 안전하게 해제합니다.
        /// </summary>
        private void OnDestroy()
        {
            if (_viewModel != null)
                _viewModel.StateChanged -= Refresh;
        }

        /// <summary>
        /// 현재 GameObject를 Screen Space Overlay Canvas로 구성합니다.
        /// </summary>
        private void BuildCanvas()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();
        }

        /// <summary>
        /// 배치, 편집, Grid 확장, Snapshot 기능을 담는 왼쪽 패널을 구성합니다.
        /// </summary>
        private void BuildLeftPanel()
        {
            GameObject panel = CreatePanel("Left Panel", transform);
            RectTransform rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(PANEL_MARGIN, 0f);
            rect.sizeDelta = new Vector2(LEFT_PANEL_WIDTH, -PANEL_MARGIN * 2f);

            VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 12, 12);
            layout.spacing = ELEMENT_SPACING;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;

            CreateLabel("Title", panel.transform, "MAP RECONSTRUCTION POC", TITLE_FONT_SIZE, TextAnchor.MiddleLeft, PrimaryTextColor, 34f);
            _modeText = CreateLabel("Mode", panel.transform, string.Empty, BASE_FONT_SIZE, TextAnchor.MiddleLeft, PrimaryTextColor, ELEMENT_HEIGHT);
            _rotationText = CreateLabel("Rotation", panel.transform, string.Empty, SMALL_FONT_SIZE, TextAnchor.MiddleLeft, MutedTextColor, 24f);
            _selectedText = CreateLabel("Selected", panel.transform, string.Empty, SMALL_FONT_SIZE, TextAnchor.MiddleLeft, MutedTextColor, 44f);
            _gridSizeText = CreateLabel("Grid Size", panel.transform, string.Empty, SMALL_FONT_SIZE, TextAnchor.MiddleLeft, MutedTextColor, 24f);

            CreateSectionLabel(panel.transform, "배치 종류");
            CreateLabel(
                "Placement Drag Help",
                panel.transform,
                "팔레트 항목을 좌클릭한 채 Grid로 드래그하고 원하는 셀에서 놓으세요.",
                SMALL_FONT_SIZE,
                TextAnchor.UpperLeft,
                MutedTextColor,
                42f);
            BuildPlaceableButtons(panel.transform);

            CreateSectionLabel(panel.transform, "편집");
            CreateHorizontalButtonRow(panel.transform, out _undoButton, "Undo", _viewModel.Undo, out _redoButton, "Redo", _viewModel.Redo);
            CreateButton("Camera Reset", panel.transform, "Camera Reset", _viewModel.ResetCamera, ELEMENT_HEIGHT);
            CreateLabel(
                "Edit Help",
                panel.transform,
                "이동: 배치물을 좌클릭 드래그\n회전: 들고 있을 때 우클릭 또는 R\n삭제: 배치물을 짧게 우클릭\n취소: Esc",
                SMALL_FONT_SIZE,
                TextAnchor.UpperLeft,
                MutedTextColor,
                76f);

            CreateSectionLabel(panel.transform, "Grid 확장");
            CreateLabel(
                "Grid Expansion Help",
                panel.transform,
                "활성 Grid 외곽의 + 위치를 좌클릭하면 해당 셀 하나가 즉시 확장됩니다.",
                SMALL_FONT_SIZE,
                TextAnchor.UpperLeft,
                MutedTextColor,
                48f);

            CreateSectionLabel(panel.transform, "지도 Snapshot");
            CreateLabel(
                "Snapshot Help",
                panel.transform,
                "수동 Snapshot은 최대 10개입니다. Stage를 클리어하면 당시 지도는 별도의 보호된 Snapshot으로 자동 보존됩니다.",
                SMALL_FONT_SIZE,
                TextAnchor.UpperLeft,
                MutedTextColor,
                54f);
            _snapshotText = CreateLabel("Snapshot Label", panel.transform, string.Empty, SMALL_FONT_SIZE, TextAnchor.MiddleLeft, MutedTextColor, 54f);
            CreateHorizontalButtonRow(panel.transform, out _, "◀ 이전", _viewModel.SelectPreviousSnapshot, out _, "다음 ▶", _viewModel.SelectNextSnapshot);
            CreateHorizontalButtonRow(panel.transform, out _saveSnapshotButton, "저장", _viewModel.SaveSnapshot, out _, "불러오기", _viewModel.LoadSelectedSnapshot);
            _deleteSnapshotButton = CreateButton("Delete Snapshot", panel.transform, "Snapshot 삭제", _viewModel.DeleteSelectedSnapshot, ELEMENT_HEIGHT);
        }

        /// <summary>
        /// 자연어 단서와 완료 검증 버튼을 담는 오른쪽 패널을 구성합니다.
        /// </summary>
        private void BuildRightPanel()
        {
            GameObject panel = CreatePanel("Right Panel", transform);
            RectTransform rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-PANEL_MARGIN, 0f);
            rect.sizeDelta = new Vector2(RIGHT_PANEL_WIDTH, -PANEL_MARGIN * 2f);

            VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 14, 14);
            layout.spacing = ELEMENT_SPACING;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;

            _stageText = CreateLabel("Stage Title", panel.transform, string.Empty, TITLE_FONT_SIZE, TextAnchor.MiddleLeft, PrimaryTextColor, 34f);
            _stageObjectiveText = CreateLabel("Stage Objective", panel.transform, string.Empty, SMALL_FONT_SIZE, TextAnchor.UpperLeft, MutedTextColor, 62f);
            CreateLabel(
                "Stage Progress Help",
                panel.transform,
                "정답 검증에 성공하면 클리어 지도를 자동 Snapshot으로 보존한 뒤 다음 Stage로 즉시 이동합니다. 이전 Stage로 돌아갈 수 없습니다.",
                SMALL_FONT_SIZE,
                TextAnchor.UpperLeft,
                MutedTextColor,
                62f);
            CreateButton("Reset Stage", panel.transform, "현재 Stage 초기화", _viewModel.ResetStage, ELEMENT_HEIGHT);

            CreateLabel("Clue Title", panel.transform, "획득한 단서", TITLE_FONT_SIZE, TextAnchor.MiddleLeft, PrimaryTextColor, 34f);
            CreateLabel(
                "Clue Help",
                panel.transform,
                "아래 자연어 단서를 직접 해석해 정답을 추론하세요. 검증 시 누락된 정답과 관련된 단서가 붉게 강조됩니다.",
                SMALL_FONT_SIZE,
                TextAnchor.UpperLeft,
                MutedTextColor,
                52f);

            _clueText = CreateLabel("Clues", panel.transform, string.Empty, SMALL_FONT_SIZE, TextAnchor.UpperLeft, PrimaryTextColor, 610f);
            _clueText.supportRichText = true;
            _clueText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _clueText.verticalOverflow = VerticalWrapMode.Truncate;

            CreateButton("Validate", panel.transform, "제작 완료 / 정답 검증", _viewModel.ValidateMap, 42f);
        }

        /// <summary>
        /// 화면 상단 중앙에 0~24시간 자유 Slider와 현재 시각을 구성합니다.
        /// </summary>
        private void BuildTopTimePanel()
        {
            GameObject panel = CreatePanel("Time Panel", transform);
            RectTransform rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -PANEL_MARGIN);
            rect.sizeDelta = new Vector2(460f, 88f);

            _timeText = CreateLabel("Time Label", panel.transform, string.Empty, BASE_FONT_SIZE, TextAnchor.UpperCenter, PrimaryTextColor, 34f);
            RectTransform timeRect = _timeText.rectTransform;
            timeRect.anchorMin = new Vector2(0f, 1f);
            timeRect.anchorMax = new Vector2(1f, 1f);
            timeRect.pivot = new Vector2(0.5f, 1f);
            timeRect.anchoredPosition = new Vector2(0f, -8f);
            timeRect.sizeDelta = new Vector2(-20f, 28f);

            _timeSlider = CreateSlider(panel.transform);
            RectTransform sliderRect = _timeSlider.GetComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0f, 0f);
            sliderRect.anchorMax = new Vector2(1f, 0f);
            sliderRect.pivot = new Vector2(0.5f, 0f);
            sliderRect.anchoredPosition = new Vector2(0f, 12f);
            sliderRect.sizeDelta = new Vector2(-28f, 28f);
            _timeSlider.minValue = 0f;
            _timeSlider.maxValue = 24f;
            _timeSlider.wholeNumbers = false;
            _timeSlider.onValueChanged.AddListener(_viewModel.SetTime);
        }

        /// <summary>
        /// 화면 하단 중앙에 현재 조작 결과와 오류 안내 상태를 표시합니다.
        /// </summary>
        private void BuildBottomStatusPanel()
        {
            GameObject panel = CreatePanel("Status Panel", transform);
            RectTransform rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, PANEL_MARGIN);
            rect.sizeDelta = new Vector2(760f, 72f);

            _statusText = CreateLabel("Status", panel.transform, string.Empty, SMALL_FONT_SIZE, TextAnchor.MiddleCenter, PrimaryTextColor, 64f);
            RectTransform statusRect = _statusText.rectTransform;
            statusRect.anchorMin = Vector2.zero;
            statusRect.anchorMax = Vector2.one;
            statusRect.offsetMin = new Vector2(12f, 6f);
            statusRect.offsetMax = new Vector2(-12f, -6f);
        }

        /// <summary>
        /// ViewModel에 등록된 모든 Placeable Option을 선택 버튼으로 생성합니다.
        /// </summary>
        private void BuildPlaceableButtons(Transform parent)
        {
            for (int i = 0; i < _viewModel.PlaceableOptions.Count; i++)
            {
                MapPlaceableOptionViewData option = _viewModel.PlaceableOptions[i];
                string capturedId = option.Id;
                Button button = CreateButton(
                    $"Placeable_{option.Id}",
                    parent,
                    $"{option.DisplayName}  [{option.CategoryName}]",
                    null,
                    ELEMENT_HEIGHT);
                MapPlaceableDragSource dragSource = button.gameObject.AddComponent<MapPlaceableDragSource>();
                dragSource.Initialize(_viewModel, capturedId);
            }
        }

        /// <summary>
        /// ViewModel의 현재 상태를 기존 UI 컴포넌트에 반영하며 UI를 재생성하지 않습니다.
        /// </summary>
        private void Refresh()
        {
            if (_viewModel == null)
                return;

            _modeText.text = _viewModel.ModeLabel;
            _rotationText.text = _viewModel.RotationLabel;
            _selectedText.text = _viewModel.SelectedPlacementLabel;
            MapGridBounds bounds = _viewModel.GridBounds;
            _gridSizeText.text = $"활성 Cell: {_viewModel.ActiveGridCellCount}   Bounds {bounds.Width} x {bounds.Height}   X[{bounds.MinX}..{bounds.MaxX}] Y[{bounds.MinY}..{bounds.MaxY}]";
            _statusText.text = _viewModel.StatusMessage;
            _timeText.text = $"{_viewModel.TimeLabel}   |   태양: East → West";
            _snapshotText.text = _viewModel.SnapshotLabel;
            _timeSlider.SetValueWithoutNotify(_viewModel.TimeOfDay);
            _undoButton.interactable = _viewModel.CanUndo;
            _redoButton.interactable = _viewModel.CanRedo;
            _saveSnapshotButton.interactable = _viewModel.CanSaveSnapshot;
            _deleteSnapshotButton.interactable = _viewModel.CanDeleteSelectedSnapshot;
            _stageText.text = _viewModel.StageLabel;
            _stageObjectiveText.text = _viewModel.StageObjective;
            RefreshClueText();
        }

        /// <summary>
        /// 누락된 Solution과 연결된 모든 단서를 Rich Text 색상으로 한 번에 강조합니다.
        /// </summary>
        private void RefreshClueText()
        {
            _clueBuilder.Clear();

            for (int i = 0; i < _viewModel.Clues.Count; i++)
            {
                MapClueViewData clue = _viewModel.Clues[i];

                if (clue.IsHighlighted)
                    _clueBuilder.Append("<color=#FF5555><b>");

                _clueBuilder.Append(i + 1);
                _clueBuilder.Append(". [");
                _clueBuilder.Append(clue.Source);
                _clueBuilder.Append("] ");
                _clueBuilder.Append(clue.Speaker);
                _clueBuilder.Append("\n");
                _clueBuilder.Append(clue.DisplayText);

                if (clue.IsHighlighted)
                    _clueBuilder.Append("</b></color>");

                _clueBuilder.Append("\n\n");
            }

            _clueText.text = _clueBuilder.ToString();
        }

        /// <summary>
        /// 고정 높이의 섹션 제목 Text를 만듭니다.
        /// </summary>
        private void CreateSectionLabel(Transform parent, string text)
        {
            CreateLabel($"Section_{text}", parent, text, BASE_FONT_SIZE, TextAnchor.MiddleLeft, PrimaryTextColor, 26f);
        }

        /// <summary>
        /// 동일 너비의 버튼 두 개를 한 행에 배치하고 필요 시 호출자에게 Button 참조를 반환합니다.
        /// </summary>
        private void CreateHorizontalButtonRow(
            Transform parent,
            out Button firstButton,
            string firstText,
            UnityEngine.Events.UnityAction firstAction,
            out Button secondButton,
            string secondText,
            UnityEngine.Events.UnityAction secondAction)
        {
            GameObject row = new GameObject("Button Row", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            LayoutElement rowLayout = row.AddComponent<LayoutElement>();
            rowLayout.preferredHeight = ELEMENT_HEIGHT;
            HorizontalLayoutGroup horizontal = row.AddComponent<HorizontalLayoutGroup>();
            horizontal.spacing = ELEMENT_SPACING;
            horizontal.childControlWidth = true;
            horizontal.childControlHeight = true;
            horizontal.childForceExpandWidth = true;
            horizontal.childForceExpandHeight = true;

            firstButton = CreateButton("First", row.transform, firstText, firstAction, ELEMENT_HEIGHT);
            secondButton = CreateButton("Second", row.transform, secondText, secondAction, ELEMENT_HEIGHT);
        }

        /// <summary>
        /// 공통 스타일의 배경 패널을 생성합니다.
        /// </summary>
        private static GameObject CreatePanel(string name, Transform parent)
        {
            GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            Image image = panel.GetComponent<Image>();
            image.color = PanelColor;
            return panel;
        }

        /// <summary>
        /// 공통 Font와 색상을 사용하는 Text를 생성합니다.
        /// </summary>
        private Text CreateLabel(
            string name,
            Transform parent,
            string text,
            int fontSize,
            TextAnchor alignment,
            Color color,
            float preferredHeight)
        {
            GameObject labelObject = new GameObject(name, typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(parent, false);
            Text label = labelObject.GetComponent<Text>();
            label.font = _font;
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = alignment;
            label.color = color;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            LayoutElement layout = labelObject.AddComponent<LayoutElement>();
            layout.preferredHeight = preferredHeight;
            return label;
        }

        /// <summary>
        /// 공통 스타일과 Click Action을 가진 Button을 생성합니다.
        /// </summary>
        private Button CreateButton(
            string name,
            Transform parent,
            string text,
            UnityEngine.Events.UnityAction action,
            float preferredHeight)
        {
            GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            Image image = buttonObject.GetComponent<Image>();
            image.color = ButtonColor;
            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;

            if (action != null)
                button.onClick.AddListener(action);
            LayoutElement layout = buttonObject.AddComponent<LayoutElement>();
            layout.preferredHeight = preferredHeight;

            Text label = CreateLabel("Label", buttonObject.transform, text, SMALL_FONT_SIZE, TextAnchor.MiddleCenter, ButtonTextColor, preferredHeight);
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(6f, 2f);
            labelRect.offsetMax = new Vector2(-6f, -2f);
            return button;
        }

        /// <summary>
        /// 최소한의 Runtime Sprite 없이도 동작하는 uGUI Slider 계층을 생성합니다.
        /// </summary>
        private Slider CreateSlider(Transform parent)
        {
            GameObject sliderObject = new GameObject("Time Slider", typeof(RectTransform), typeof(Slider));
            sliderObject.transform.SetParent(parent, false);
            Slider slider = sliderObject.GetComponent<Slider>();

            GameObject backgroundObject = new GameObject("Background", typeof(RectTransform), typeof(Image));
            backgroundObject.transform.SetParent(sliderObject.transform, false);
            RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
            backgroundRect.anchorMin = new Vector2(0f, 0.35f);
            backgroundRect.anchorMax = new Vector2(1f, 0.65f);
            backgroundRect.offsetMin = Vector2.zero;
            backgroundRect.offsetMax = Vector2.zero;
            Image backgroundImage = backgroundObject.GetComponent<Image>();
            backgroundImage.color = new Color(0.3f, 0.3f, 0.28f, 1f);

            GameObject fillAreaObject = new GameObject("Fill Area", typeof(RectTransform));
            fillAreaObject.transform.SetParent(sliderObject.transform, false);
            RectTransform fillAreaRect = fillAreaObject.GetComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0f, 0.35f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.65f);
            fillAreaRect.offsetMin = new Vector2(6f, 0f);
            fillAreaRect.offsetMax = new Vector2(-6f, 0f);

            GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObject.transform.SetParent(fillAreaObject.transform, false);
            RectTransform fillRect = fillObject.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            Image fillImage = fillObject.GetComponent<Image>();
            fillImage.color = new Color(0.86f, 0.75f, 0.38f, 1f);

            GameObject handleAreaObject = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaObject.transform.SetParent(sliderObject.transform, false);
            RectTransform handleAreaRect = handleAreaObject.GetComponent<RectTransform>();
            handleAreaRect.anchorMin = Vector2.zero;
            handleAreaRect.anchorMax = Vector2.one;
            handleAreaRect.offsetMin = new Vector2(8f, 0f);
            handleAreaRect.offsetMax = new Vector2(-8f, 0f);

            GameObject handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleObject.transform.SetParent(handleAreaObject.transform, false);
            RectTransform handleRect = handleObject.GetComponent<RectTransform>();
            handleRect.sizeDelta = new Vector2(18f, 28f);
            Image handleImage = handleObject.GetComponent<Image>();
            handleImage.color = new Color(0.95f, 0.94f, 0.88f, 1f);

            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }
    }
}
