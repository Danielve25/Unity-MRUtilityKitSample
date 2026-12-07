// Copyright (c) Meta Platforms, Inc. and affiliates.

using UnityEngine;

namespace Meta.XR.MRUtilityKitSamples.QRCodeDetection
{
    /// <summary>
    /// Editable list of QR code contents and the figure displayed for each one.
    /// </summary>
    /// <remarks>
    /// Add or edit entries in <see cref="Entries"/>. The payload is compared against the text
    /// decoded from the QR code and the first matching entry wins. These entries are used when
    /// the <see cref="QRCodeFigureSpawner"/> has no rules assigned in the Inspector.
    /// </remarks>
    public static class QRCodeFigureCatalog
    {
        /// <summary>
        /// QR code contents and their figures. Edit this array and rebuild the app.
        /// </summary>
        public static readonly Entry[] Entries =
        {
            new("cube", QRCodeFigureSpawner.FigureShape.Cube, new Color(1f, 0.45f, 0.1f)),
            new("cubo", QRCodeFigureSpawner.FigureShape.Cube, new Color(1f, 0.45f, 0.1f)),
            new("sphere", QRCodeFigureSpawner.FigureShape.Sphere, new Color(0.1f, 0.75f, 1f)),
            new("esfera", QRCodeFigureSpawner.FigureShape.Sphere, new Color(0.1f, 0.75f, 1f)),
            new("cylinder", QRCodeFigureSpawner.FigureShape.Cylinder, new Color(0.15f, 0.85f, 0.3f)),
            new("cilindro", QRCodeFigureSpawner.FigureShape.Cylinder, new Color(0.15f, 0.85f, 0.3f)),
            new("capsule", QRCodeFigureSpawner.FigureShape.Capsule, new Color(1f, 0.2f, 0.2f)),
            new("capsula", QRCodeFigureSpawner.FigureShape.Capsule, new Color(1f, 0.2f, 0.2f)),
            new("cone", QRCodeFigureSpawner.FigureShape.Cone, new Color(1f, 0.85f, 0.1f)),
            new("cono", QRCodeFigureSpawner.FigureShape.Cone, new Color(1f, 0.85f, 0.1f)),
            new("pyramid", QRCodeFigureSpawner.FigureShape.Pyramid, new Color(0.75f, 0.2f, 1f)),
            new("piramide", QRCodeFigureSpawner.FigureShape.Pyramid, new Color(0.75f, 0.2f, 1f)),
            new("decadedro", QRCodeFigureSpawner.FigureShape.Cone, new Color(0.75f, 0.2f, 1f)),

            // Your own picture: assign it to the Image field of the QRCodeFigureSpawner
            // component on QRCodePrefab. Until then a checkerboard placeholder is shown.
            new("image", QRCodeFigureSpawner.FigureShape.Image, Color.white, 0.12f),
            new("imagen", QRCodeFigureSpawner.FigureShape.Image, Color.white, 0.12f),

            // Gallery: fill the Gallery list of the QRCodeFigureSpawner with the pictures
            // you want to show together, like a small photo wall floating over the code.
            new("galeria de imagenes", QRCodeFigureSpawner.FigureShape.Gallery, Color.white, 0.08f),
            new("galería de imágenes", QRCodeFigureSpawner.FigureShape.Gallery, Color.white, 0.08f),
            new("galeria de imágenes", QRCodeFigureSpawner.FigureShape.Gallery, Color.white, 0.08f),
            new("galería de imagenes", QRCodeFigureSpawner.FigureShape.Gallery, Color.white, 0.08f),
            new("gallery", QRCodeFigureSpawner.FigureShape.Gallery, Color.white, 0.08f),
        };

        /// <summary>
        /// One QR code content and the figure it spawns.
        /// </summary>
        public readonly struct Entry
        {
            public Entry(string payload, QRCodeFigureSpawner.FigureShape shape, Color color, float size = 0.06f)
            {
                Payload = payload;
                Shape = shape;
                Color = color;
                Size = size;
            }

            /// <summary>Text decoded from the QR code.</summary>
            public string Payload { get; }

            /// <summary>Figure spawned when the payload matches.</summary>
            public QRCodeFigureSpawner.FigureShape Shape { get; }

            /// <summary>Tint applied to the figure.</summary>
            public Color Color { get; }

            /// <summary>Size in meters. For images it is the longest side.</summary>
            public float Size { get; }
        }
    }
}
