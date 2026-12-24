using System;
using System.Collections.Generic;

namespace EmberCrpg.Domain.Forge
{
    public sealed class ImageGenKindTemplate
    {
        // Fidelity is a CONFIG VARIABLE per kind. 1-step SDXL-Turbo looked better + is faster than 4-step
        // (and 4-step was especially bad on small canvases). Change here to retune any kind instantly.
        private const int TurboSteps = 1;
        private const float TurboGuidance = 0f;
        private const string SharedNegativePrompt =
            "blurry, lowres, text, watermark, extra limbs, deformed, multiple, group, collage, tiled, grid, many objects, two heads, scattered, border, frame";

        private static readonly Dictionary<AssetKind, ImageGenKindTemplate> Templates =
            new Dictionary<AssetKind, ImageGenKindTemplate>
            {
                [AssetKind.NpcBillboard] = new ImageGenKindTemplate(
                    AssetKind.NpcBillboard,
                    512,
                    768,
                    TurboSteps,
                    TurboGuidance,
                    "full-body {subject}, flat front view, dark fantasy, plain background",
                    SharedNegativePrompt),
                // Short on purpose: the model reads 77 pieces of a prompt, and the person needs about fifty of them.
                [AssetKind.Portrait] = new ImageGenKindTemplate(
                    AssetKind.Portrait,
                    512,
                    512,
                    TurboSteps,
                    TurboGuidance,
                    "a head-and-shoulders portrait of {subject}, one person, facing forward, plain dark background, dark fantasy, painterly",
                    SharedNegativePrompt),
                [AssetKind.Item] = new ImageGenKindTemplate(
                    AssetKind.Item,
                    512,
                    512,
                    TurboSteps,
                    TurboGuidance,
                    "a single {subject}, one object, centered, isolated on a plain flat background, studio product shot, sharp focus, dark fantasy",
                    SharedNegativePrompt),
                [AssetKind.Furniture] = new ImageGenKindTemplate(
                    AssetKind.Furniture,
                    512,
                    512,
                    TurboSteps,
                    TurboGuidance,
                    "a {subject}, dark fantasy, plain background",
                    SharedNegativePrompt),
                [AssetKind.Logo] = new ImageGenKindTemplate(
                    AssetKind.Logo,
                    512,
                    512,
                    TurboSteps,
                    TurboGuidance,
                    "minimal heraldic emblem of {subject}, flat, gold on dark",
                    SharedNegativePrompt),
                [AssetKind.InventoryIcon] = new ImageGenKindTemplate(
                    AssetKind.InventoryIcon,
                    512,
                    512,
                    TurboSteps,
                    TurboGuidance,
                    "inventory icon of {subject}, top-down, plain dark background",
                    SharedNegativePrompt),
                [AssetKind.EnvironmentProp] = new ImageGenKindTemplate(
                    AssetKind.EnvironmentProp,
                    768,
                    512,
                    TurboSteps,
                    TurboGuidance,
                    "{subject} establishing shot, dark fantasy",
                    SharedNegativePrompt),
                // More than one person may stand in a scene, so the words that forbid a group do not belong here.
                [AssetKind.StoryScene] = new ImageGenKindTemplate(
                    AssetKind.StoryScene,
                    768,
                    512,
                    TurboSteps,
                    TurboGuidance,
                    "{subject}, one clear scene, dark fantasy, muted painterly oil, soft light",
                    "text, watermark, blurry, lowres, deformed, extra limbs, frame, border, photograph, modern clothes, modern objects, skeletons, monsters, blood"),
            };

        private static readonly IReadOnlyList<AssetKind> Kinds = new[]
        {
            AssetKind.NpcBillboard,
            AssetKind.Portrait,
            AssetKind.Item,
            AssetKind.Furniture,
            AssetKind.Logo,
            AssetKind.InventoryIcon,
            AssetKind.EnvironmentProp,
            AssetKind.StoryScene,
        };

        public ImageGenKindTemplate(
            AssetKind kind,
            int width,
            int height,
            int steps,
            float guidance,
            string promptScaffold,
            string negativePrompt)
        {
            Kind = kind;
            Width = width;
            Height = height;
            Steps = steps;
            Guidance = guidance;
            PromptScaffold = promptScaffold ?? string.Empty;
            NegativePrompt = negativePrompt ?? string.Empty;
        }

        public AssetKind Kind { get; }
        public int Width { get; }
        public int Height { get; }
        public int Steps { get; }
        public float Guidance { get; }
        public string PromptScaffold { get; }
        public string NegativePrompt { get; }

        public static IReadOnlyList<AssetKind> AllKinds => Kinds;

        public static ImageGenKindTemplate For(AssetKind kind)
        {
            return Templates[kind];
        }
    }
}
