using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PicrossGame
{
    public partial class MainWindow : Window
    {
        private int[,]? solution;
        private int gridSize = 0;

        private enum CellState { Hidden, Revealed, WrongReveal, Flagged }
        private CellState[,]? cellStates;

        private Button[,]? cellButtons;

        private DispatcherTimer? timer;
        private DateTime startTime;
        private bool gameRunning = false;
        private bool gameOver = false;

        private int errorCount = 0;

        private int cellSize = 40;

        private const string FLAG_SYMBOL = "?";
        private const string WRONG_SYMBOL = "X";

        public MainWindow()
        {
            InitializeComponent();
            SetupTimer();
        }

        private void SetupTimer()
        {
            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Tick += Timer_Tick;
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (!gameRunning || gameOver) return;
            var elapsed = DateTime.Now - startTime;
            txtTime.Text = elapsed.ToString(@"mm\:ss");
        }

        private void btnLoad_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog();
            dlg.Filter = "Szöveges fájl (*.txt)|*.txt|Minden fájl (*.*)|*.*";
            dlg.Title = "Pálya betöltése";
            if (dlg.ShowDialog() != true) return;

            try
            {
                LoadPuzzle(dlg.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Hiba a fájl betöltésekor:\n" + ex.Message, "Hiba", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadPuzzle(string path)
        {
            var lines = File.ReadAllLines(path);

            var validLines = new List<string>();
            foreach (var l in lines)
            {
                if (!string.IsNullOrWhiteSpace(l))
                    validLines.Add(l.Trim());
            }

            int rows = validLines.Count;
            if (rows == 0) throw new Exception("A fájl üres!");

            var firstRowParts = validLines[0].Split(';');
            int cols = firstRowParts.Length;

            if (rows != cols)
                throw new Exception($"A pálya nem négyzetes! ({rows} sor, {cols} oszlop)");

            if (rows != 5 && rows != 10 && rows != 15 && rows != 20)
                throw new Exception($"Nem megfelelő méret: {rows}x{cols}. Elfogadott: 5x5, 10x10, 15x15, 20x20");

            solution = new int[rows, cols];
            for (int r = 0; r < rows; r++)
            {
                var parts = validLines[r].Split(';');
                if (parts.Length != cols)
                    throw new Exception($"{r + 1}. sor hibás: {parts.Length} érték helyett {cols} kellene.");

                for (int c = 0; c < cols; c++)
                {
                    if (!int.TryParse(parts[c].Trim(), out int val) || (val != 0 && val != 1))
                        throw new Exception($"Hibás érték a {r + 1}. sorban, {c + 1}. oszlopban: '{parts[c]}'");
                    solution[r, c] = val;
                }
            }

            gridSize = rows;
            txtFileInfo.Text = $"Betöltve: {Path.GetFileName(path)} ({gridSize}x{gridSize})";
            txtFileInfo.Foreground = Brushes.DarkGreen;

            cellSize = gridSize == 5 ? 55 : gridSize == 10 ? 45 : gridSize == 15 ? 35 : 28;

            StartNewGame();
            btnNewGame.IsEnabled = true;
        }

        private void StartNewGame()
        {
            if (solution == null) return;

            gameOver = false;
            gameRunning = true;
            errorCount = 0;
            txtErrors.Text = "0";
            txtStatus.Text = "";

            cellStates = new CellState[gridSize, gridSize];

            startTime = DateTime.Now;
            timer?.Start();

            BuildGameBoard();
        }

        private void btnNewGame_Click(object sender, RoutedEventArgs e)
        {
            StartNewGame();
        }

        private void BuildGameBoard()
        {
            if (solution == null) return;

            var rowClues = CalcRowClues();
            var colClues = CalcColClues();

            int maxRowClueLen = 0;
            foreach (var clue in rowClues)
                maxRowClueLen = Math.Max(maxRowClueLen, clue.Count);
            int maxColClueLen = 0;
            foreach (var clue in colClues)
                maxColClueLen = Math.Max(maxColClueLen, clue.Count);

            int clueColWidth = 30;
            int clueRowHeight = 20;

            int offsetLeft = maxRowClueLen * clueColWidth + 5;
            int offsetTop  = maxColClueLen * clueRowHeight + 5;

            int totalWidth  = offsetLeft + gridSize * cellSize + 10;
            int totalHeight = offsetTop  + gridSize * cellSize + 10;

            gameArea.Children.Clear();
            gameArea.Width  = totalWidth;
            gameArea.Height = totalHeight;

            var boardBg = new Border
            {
                Width  = gridSize * cellSize + 2,
                Height = gridSize * cellSize + 2,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(2),
                Background = Brushes.White
            };
            Canvas.SetLeft(boardBg, offsetLeft - 1);
            Canvas.SetTop(boardBg, offsetTop - 1);

            var canvas = new Canvas { Width = totalWidth, Height = totalHeight };
            gameArea.Children.Add(canvas);

            canvas.Children.Add(boardBg);

            for (int r = 0; r < gridSize; r++)
            {
                var clue = rowClues[r];
                for (int i = 0; i < clue.Count; i++)
                {
                    int xIdx = maxRowClueLen - clue.Count + i;
                    var tb = new TextBlock
                    {
                        Text = clue[i].ToString(),
                        Width = clueColWidth - 2,
                        Height = cellSize,
                        TextAlignment = TextAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        FontSize = cellSize >= 40 ? 14 : 11,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.Black
                    };
                    tb.Padding = new Thickness(0, (cellSize - 18) / 2.0, 0, 0);
                    Canvas.SetLeft(tb, xIdx * clueColWidth);
                    Canvas.SetTop(tb, offsetTop + r * cellSize);
                    canvas.Children.Add(tb);
                }
            }

            for (int c = 0; c < gridSize; c++)
            {
                var clue = colClues[c];
                for (int i = 0; i < clue.Count; i++)
                {
                    int yIdx = maxColClueLen - clue.Count + i;
                    var tb = new TextBlock
                    {
                        Text = clue[i].ToString(),
                        Width = cellSize,
                        Height = clueRowHeight,
                        TextAlignment = TextAlignment.Center,
                        FontSize = 11,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.Black
                    };
                    Canvas.SetLeft(tb, offsetLeft + c * cellSize);
                    Canvas.SetTop(tb, yIdx * clueRowHeight);
                    canvas.Children.Add(tb);
                }
            }

            cellButtons = new Button[gridSize, gridSize];
            for (int r = 0; r < gridSize; r++)
            {
                for (int c = 0; c < gridSize; c++)
                {
                    var btn = new Button
                    {
                        Width  = cellSize - 1,
                        Height = cellSize - 1,
                        Background = Brushes.LightGray,
                        BorderBrush = Brushes.Gray,
                        BorderThickness = new Thickness(1),
                        Content = "",
                        FontSize = cellSize >= 40 ? 16 : 12,
                        FontWeight = FontWeights.Bold,
                        Padding = new Thickness(0),
                        Tag = (r, c)
                    };

                    btn.Click += Cell_LeftClick;
                    btn.PreviewMouseRightButtonDown += Cell_RightClick;

                    Canvas.SetLeft(btn, offsetLeft + c * cellSize);
                    Canvas.SetTop(btn,  offsetTop  + r * cellSize);

                    canvas.Children.Add(btn);
                    cellButtons[r, c] = btn;
                }
            }

            if (gridSize > 5)
            {
                for (int i = 5; i < gridSize; i += 5)
                {
                    var hLine = new System.Windows.Shapes.Rectangle
                    {
                        Width = gridSize * cellSize,
                        Height = 2,
                        Fill = Brushes.DarkGray
                    };
                    Canvas.SetLeft(hLine, offsetLeft);
                    Canvas.SetTop(hLine, offsetTop + i * cellSize - 1);
                    canvas.Children.Add(hLine);

                    var vLine = new System.Windows.Shapes.Rectangle
                    {
                        Width = 2,
                        Height = gridSize * cellSize,
                        Fill = Brushes.DarkGray
                    };
                    Canvas.SetLeft(vLine, offsetLeft + i * cellSize - 1);
                    Canvas.SetTop(vLine, offsetTop);
                    canvas.Children.Add(vLine);
                }
            }
        }

        private void Cell_LeftClick(object sender, RoutedEventArgs e)
        {
            if (gameOver || !gameRunning) return;
            if (sender is not Button btn) return;

            var (r, c) = ((int, int))btn.Tag;
            if (cellStates == null || solution == null || cellButtons == null) return;

            var state = cellStates[r, c];
            if (state == CellState.Revealed || state == CellState.WrongReveal) return;

            if (solution[r, c] == 1)
            {
                cellStates[r, c] = CellState.Revealed;
                btn.Background = new SolidColorBrush(Color.FromRgb(70, 130, 180));
                btn.Content = "";
                btn.IsEnabled = false;
                CheckWin();
            }
            else
            {
                cellStates[r, c] = CellState.WrongReveal;
                btn.Background = new SolidColorBrush(Color.FromRgb(255, 200, 200));
                btn.Content = WRONG_SYMBOL;
                btn.Foreground = Brushes.Red;
                btn.IsEnabled = false;
                errorCount++;
                txtErrors.Text = errorCount.ToString();
            }
        }

        private void Cell_RightClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Right) return;
            if (gameOver || !gameRunning) return;
            if (sender is not Button btn) return;

            var (r, c) = ((int, int))btn.Tag;
            if (cellStates == null) return;

            var state = cellStates[r, c];
            if (state == CellState.Revealed || state == CellState.WrongReveal) return;

            if (state == CellState.Hidden)
            {
                cellStates[r, c] = CellState.Flagged;
                btn.Content = FLAG_SYMBOL;
                btn.Foreground = new SolidColorBrush(Color.FromRgb(255, 140, 0));
                btn.Background = new SolidColorBrush(Color.FromRgb(255, 255, 200));
            }
            else if (state == CellState.Flagged)
            {
                cellStates[r, c] = CellState.Hidden;
                btn.Content = "";
                btn.Background = Brushes.LightGray;
            }

            e.Handled = true;
        }

        private void CheckWin()
        {
            if (solution == null || cellStates == null) return;

            for (int r = 0; r < gridSize; r++)
                for (int c = 0; c < gridSize; c++)
                    if (solution[r, c] == 1 && cellStates[r, c] != CellState.Revealed)
                        return;

            gameOver = true;
            gameRunning = false;
            timer?.Stop();

            var elapsed = DateTime.Now - startTime;
            txtStatus.Text = "GRATULÁLOK! NYERTÉL!";
            txtStatus.Foreground = Brushes.Green;

            MessageBox.Show(
                $"Gratulálok! Megoldottad a pályát!\n\n" +
                $"Idő: {elapsed:mm\\:ss}\n" +
                $"Hibák: {errorCount}",
                "Nyertél!",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private List<List<int>> CalcRowClues()
        {
            var result = new List<List<int>>();
            for (int r = 0; r < gridSize; r++)
            {
                var clue = new List<int>();
                int count = 0;
                for (int c = 0; c < gridSize; c++)
                {
                    if (solution![r, c] == 1)
                        count++;
                    else
                    {
                        if (count > 0) { clue.Add(count); count = 0; }
                    }
                }
                if (count > 0) clue.Add(count);
                if (clue.Count == 0) clue.Add(0);
                result.Add(clue);
            }
            return result;
        }

        private List<List<int>> CalcColClues()
        {
            var result = new List<List<int>>();
            for (int c = 0; c < gridSize; c++)
            {
                var clue = new List<int>();
                int count = 0;
                for (int r = 0; r < gridSize; r++)
                {
                    if (solution![r, c] == 1)
                        count++;
                    else
                    {
                        if (count > 0) { clue.Add(count); count = 0; }
                    }
                }
                if (count > 0) clue.Add(count);
                if (clue.Count == 0) clue.Add(0);
                result.Add(clue);
            }
            return result;
        }
    }
}
