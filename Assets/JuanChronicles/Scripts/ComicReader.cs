using System;
using UnityEngine;
using UnityEngine.UI;

namespace AntingAnting
{
    public sealed class ComicReader : IDisposable
    {
        const int SheetColumns = 3;
        const int SheetRows = 2;
        const int PanelsPerSheet = SheetColumns * SheetRows;
        static readonly Vector2 Center = new Vector2(.5f, .5f);
        readonly ChronicleGame game;
        readonly StoryInfo data;
        readonly Action finished;
        RawImage image;
        RectTransform viewport;
        ComicStripInput input;
        Vector2 viewSize;
        int panel;
        bool disposed, complete;
        bool CanRead => !disposed && !complete && game.CanReadComic;

        public ComicReader(ChronicleGame game, string id, Action done)
        {
            this.game = game;
            finished = done;
            data = Array.Find(Illustrations.Book.stories, s => s.id == id);
            panel = Mathf.Clamp(game.StoryCursor(id), 0, data.panels - 1);
            Draw();
        }

        void Draw()
        {
            var ui = game.UI;
            ui.Reset();
            ChronicleUI.Background(ui.Full, new Color32(17, 15, 22, 255));
            ui.Backdrop("Design/credits_frame").color = new Color(1, 1, 1, .42f);
            viewport = ChronicleUI.Rect(ui.Body, "Comic frame", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            ChronicleUI.Background(viewport, Color.clear, true);
            image = ui.Picture(ChronicleUI.At(viewport, "Illustration", Center, 0, 0, 0, 0), (Texture2D)null);
            input = viewport.gameObject.AddComponent<ComicStripInput>();
            input.Bind(() => CanRead, Turn, Finish);
            Display();
        }

        void Display()
        {
            game.Audio.Comic(data.id,panel);
            image.texture = Illustrations.Texture("Comics/" + data.id + (panel / PanelsPerSheet));
            int cell = panel % PanelsPerSheet;
            image.uvRect = new Rect(
                (cell % SheetColumns) / (float)SheetColumns,
                (SheetRows - 1 - cell / SheetColumns) / (float)SheetRows,
                1f / SheetColumns, 1f / SheetRows);
            FitPanel();
        }

        void FitPanel()
        {
            viewSize = viewport.rect.size;
            const float margin = 12;
            float aspect = (float)image.texture.width / image.texture.height * SheetRows / SheetColumns;
            float height = Mathf.Max(1, Mathf.Min(viewSize.y - 2 * margin, (viewSize.x - 2 * margin) / aspect));
            image.rectTransform.sizeDelta = new Vector2(height * aspect, height);
        }

        void Turn(int direction)
        {
            if (!CanRead) return;
            int next = panel + direction;
            if (next < 0) return;
            if (next >= data.panels) { Finish(); return; }
            CancelGesture();
            game.Input.Clear(.17f);
            panel = next;
            game.SaveStoryCursor(data.id, panel, Display);
        }

        public void Advance() => Turn(1);
        void Finish()
        {
            if (!CanRead) return;
            CancelGesture();
            complete = true;
            finished();
        }

        public void Tick()
        {
            if (disposed || !viewport) return;
            if (viewport.rect.size != viewSize) FitPanel();
        }

        internal void CancelGesture() => input.Cancel();
        public void Dispose()
        {
            CancelGesture();
            disposed = true;
        }
    }
}
