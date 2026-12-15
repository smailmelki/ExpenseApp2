using ExpenseApp.Pages;

namespace ExpenseApp.Classes
{
    public class ChartBareClass : IDrawable
    {
        readonly List<catTree> data;
        public ChartBareClass(List<catTree> Data)
        {
            this.data = Data;
        }

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            if (data == null || data.Count == 0)
                return;

            float width = dirtyRect.Width;
            float height = dirtyRect.Height;
            float baseY = height - 30;

            float p = width / data.Count;
            if (p > 50)
                p = 50;
            float margin = (width - p * data.Count) / 2;

            float x = p / 2;
            decimal max = data.Max(d => d.Cost);
            if (max <= 0m || height <= 50)
                return;

            float d = (float)max / (height - 50);
            if (d <= 0f)
                return;

            canvas.StrokeSize = Math.Max(1f, p - 20);
            foreach (var item in data)
            {
                canvas.StrokeColor = Color.FromArgb(string.IsNullOrWhiteSpace(item.color) ? "#808080" : item.color);
                canvas.StrokeLineCap = LineCap.Round;
                canvas.DrawLine(margin + x, baseY - (float)item.Cost / d, margin + x, baseY);

                canvas.FontColor = Application.Current?.UserAppTheme == AppTheme.Dark ? Colors.White : Colors.Black;
                canvas.DrawString(item.Title ?? string.Empty, margin + x - p / 2, baseY + 20, p, 10, HorizontalAlignment.Center, VerticalAlignment.Center);
                x += p;
            }
        }
    }
}
