using System;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Infrastructure.AiDm;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Sprites;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame
{
    /// <summary>A picture that may still be on its way: shows the sketch or the painting, says which of the two it is
    /// and offers another attempt when one went wrong.</summary>
    internal sealed class PaintedPicture : VisualElement
    {
        private readonly AssetGenerationRequest _request;
        private readonly Func<Sprite> _sketch;
        private readonly Image _image = new Image { scaleMode = ScaleMode.ScaleAndCrop };
        private readonly Label _note;
        private readonly Button _again;

        /// <param name="onPaper">On a light page the words under the picture are dark.</param>
        public PaintedPicture(AssetGenerationRequest request, Func<Sprite> sketch, float width, float height, Color? tint = null, bool onPaper = false)
        {
            _request = request;
            _sketch = sketch;
            name = "PaintedPicture";
            style.width = width;
            style.flexShrink = 0;
            style.alignItems = Align.Center;

            _image.style.width = width;
            _image.style.height = height;
            _image.style.flexShrink = 0;
            _image.style.overflow = Overflow.Hidden;
            _image.style.backgroundColor = InputBg;
            _image.tintColor = tint ?? Color.white;
            Border(_image, Alpha(Ink, 0.35f), 1);
            Radius(_image, 12);
            Add(_image);

            _note = Text(string.Empty, Sans, 12, onPaper ? Ink : ParchDim);
            _note.style.maxWidth = width;
            _note.style.marginTop = 4;
            _note.style.whiteSpace = WhiteSpace.Normal;
            _note.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(_note);

            _again = new Button(() => { NpcPortraitGallery.Current?.DrawAgain(_request); Refresh(); });
            ResetButton(_again);
            ApplyFont(_again, Sans);
            _again.style.fontSize = Px(12);
            _again.style.color = onPaper ? Ink : Parch;
            _again.style.whiteSpace = WhiteSpace.Normal;
            _again.style.marginTop = 4;
            _again.style.paddingTop = _again.style.paddingBottom = 4;
            _again.style.paddingLeft = _again.style.paddingRight = 6;
            Border(_again, onPaper ? Alpha(Ink, 0.4f) : PA(0.28f), 1);
            Radius(_again, 6);
            Add(_again);

            Refresh();
            schedule.Execute(Refresh).Every(250);
        }

        private void Refresh()
        {
            var (picture, state) = NpcPortraitGallery.Current?.Look(_request, _sketch) ?? (null, PictureState.NoModel);
            if (_image.sprite != picture) _image.sprite = picture;
            // Without a sketch and without a model there is nothing to look at.
            style.display = picture == null && state == PictureState.NoModel ? DisplayStyle.None : DisplayStyle.Flex;
            string shown = picture == null ? string.Empty : "Sketch. ";
            string note = state switch
            {
                PictureState.Waiting => shown + (ForgeLocator.PicturesWait?.Invoke() == true ? "The painting waits for room on the graphics card." : "The painting is on its way."),
                PictureState.NoModel => shown + "No picture model is ready.",
                PictureState.Failed => shown + "The painting failed.",
                PictureState.Damaged => shown + "The saved painting is damaged.",
                _ => string.Empty,
            };
            if (_note.text != note) _note.text = note;
            _note.style.display = note.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            _again.style.display = state is PictureState.Failed or PictureState.Damaged ? DisplayStyle.Flex : DisplayStyle.None;
            _again.text = ForgeLocator.AssetForge is OpenRouterSession ? "DRAW AGAIN (PAID)" : "DRAW AGAIN";
        }
    }
}
