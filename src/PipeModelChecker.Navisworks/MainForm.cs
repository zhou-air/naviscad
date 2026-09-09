using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PipeModelChecker.Navisworks
{
    internal sealed class MainForm : Form
    {
        private readonly ListBox _drawings = new ListBox();
        private readonly TextBox _model = new TextBox();
        private readonly TextBox _output = new TextBox();
        private readonly TextBox _status = new TextBox();
        private readonly Button _runComparison = new Button();
        private readonly Button _modelOnly = new Button();

        public MainForm()
        {
            Text = "P&ID ↔ Navisworks 管道与仪表核对工具 - V4";
            Width = 960;
            Height = 720;
            MinimumSize = new Size(820, 620);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9F);

            var chooseDrawings = new Button { Text = "选择 P&ID DWG", Left = 20, Top = 18, Width = 145 };
            chooseDrawings.Click += ChooseDrawings;
            Controls.Add(chooseDrawings);
            var clearDrawings = new Button { Text = "清空 DWG", Left = 175, Top = 18, Width = 95 };
            clearDrawings.Click += (sender, args) => _drawings.Items.Clear();
            Controls.Add(clearDrawings);

            _drawings.SetBounds(20, 55, 900, 150);
            _drawings.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_drawings);

            Controls.Add(new Label { Text = "三维模型：", Left = 20, Top = 225, Width = 80 });
            _model.SetBounds(100, 220, 700, 28);
            _model.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_model);
            var chooseModel = new Button { Text = "选择 NWC/RVM", Left = 810, Top = 218, Width = 110 };
            chooseModel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            chooseModel.Click += ChooseModel;
            Controls.Add(chooseModel);

            Controls.Add(new Label { Text = "输出目录：", Left = 20, Top = 265, Width = 80 });
            _output.SetBounds(100, 260, 700, 28);
            _output.Text = Path.Combine(Environment.CurrentDirectory, "output");
            _output.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_output);
            var chooseOutput = new Button { Text = "选择目录", Left = 810, Top = 258, Width = 110 };
            chooseOutput.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            chooseOutput.Click += ChooseOutput;
            Controls.Add(chooseOutput);

            _runComparison.Text = "开始综合核对";
            _runComparison.SetBounds(20, 310, 145, 38);
            _runComparison.Click += RunComparison;
            Controls.Add(_runComparison);

            _modelOnly.Text = "仅导出模型管线";
            _modelOnly.SetBounds(175, 310, 145, 38);
            _modelOnly.Click += RunModelOnly;
            Controls.Add(_modelOnly);

            var openOutput = new Button { Text = "打开结果目录", Left = 330, Top = 310, Width = 130, Height = 38 };
            openOutput.Click += (sender, args) => OpenDirectory(_output.Text);
            Controls.Add(openOutput);

            _status.SetBounds(20, 370, 900, 290);
            _status.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _status.Multiline = true;
            _status.ReadOnly = true;
            _status.ScrollBars = ScrollBars.Vertical;
            Controls.Add(_status);
        }

        private void ChooseDrawings(object sender, EventArgs eventArgs)
        {
            using (var dialog = new OpenFileDialog { Filter = "AutoCAD 图纸 (*.dwg)|*.dwg", Multiselect = true, Title = "选择一张或多张 P&ID DWG" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                foreach (var file in dialog.FileNames)
                    if (!_drawings.Items.Cast<string>().Contains(file, StringComparer.OrdinalIgnoreCase)) _drawings.Items.Add(file);
            }
        }

        private void ChooseModel(object sender, EventArgs eventArgs)
        {
            using (var dialog = new OpenFileDialog { Filter = "已验收模型 (*.nwc;*.rvm)|*.nwc;*.rvm", Multiselect = false, Title = "选择一份 NWC 或 RVM" })
                if (dialog.ShowDialog(this) == DialogResult.OK) _model.Text = dialog.FileName;
        }

        private void ChooseOutput(object sender, EventArgs eventArgs)
        {
            using (var dialog = new FolderBrowserDialog { SelectedPath = _output.Text, Description = "选择 Excel 输出目录" })
                if (dialog.ShowDialog(this) == DialogResult.OK) _output.Text = dialog.SelectedPath;
        }

        private void RunComparison(object sender, EventArgs eventArgs)
        {
            var drawings = _drawings.Items.Cast<string>().ToList();
            if (drawings.Count == 0) { MessageBox.Show(this, "请先选择至少一张 P&ID DWG。", "提示"); return; }
            if (string.IsNullOrWhiteSpace(_model.Text)) { MessageBox.Show(this, "请选择一份 NWC 或 RVM 模型。", "提示"); return; }
            ExecuteWithBusyState(() =>
            {
                var summary = ComparisonProcessor.Execute(drawings, _model.Text, _output.Text, Program.ResolvePidConfigPath(), Program.ResolveMatchingConfigPath(), Program.ResolveDefaultConfigPath(), Program.ResolveInstrumentConfigPath(), Program.ResolveInstrumentMatchingConfigPath(), Path.Combine(Environment.CurrentDirectory, "logs"), AppendStatus);
                var pipeStats = summary.Result.Pipes.Statistics;
                var instrumentStats = summary.Result.Instruments.Statistics;
                AppendStatus($"管道核对：精确 {pipeStats.ExactOccurrenceCount}，待确认 {pipeStats.ReviewOccurrenceCount}，模型未找到 {pipeStats.NotFoundOccurrenceCount}。");
                AppendStatus($"仪表核对：位置 {instrumentStats.ValidOccurrenceCount}，精确 {instrumentStats.ExactOccurrenceCount}，待确认 {instrumentStats.ReviewOccurrenceCount}，模型未找到 {instrumentStats.NotFoundOccurrenceCount}。");
                AppendStatus("工作簿：" + summary.ReportPath);
                MessageBox.Show(this, "综合核对已完成，工作簿已通过重开校验。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
        }

        private void RunModelOnly(object sender, EventArgs eventArgs)
        {
            if (string.IsNullOrWhiteSpace(_model.Text)) { MessageBox.Show(this, "请先选择一份 NWC 或 RVM 模型。", "提示"); return; }
            ExecuteWithBusyState(() =>
            {
                var summary = BatchProcessor.Execute(new[] { _model.Text }, _output.Text, Program.ResolveDefaultConfigPath(), Path.Combine(Environment.CurrentDirectory, "logs"), AppendStatus);
                AppendStatus($"模型管线导出完成：成功 {summary.SucceededFiles}，失败 {summary.FailedFiles}。");
                MessageBox.Show(this, "模型管线导出已完成。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
        }

        private void ExecuteWithBusyState(Action action)
        {
            _runComparison.Enabled = false;
            _modelOnly.Enabled = false;
            UseWaitCursor = true;
            _status.Clear();
            try { action(); }
            catch (Exception exception)
            {
                AppendStatus("ERROR: " + exception);
                MessageBox.Show(this, exception.Message, "处理失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UseWaitCursor = false;
                _runComparison.Enabled = true;
                _modelOnly.Enabled = true;
            }
        }

        private void AppendStatus(string message)
        {
            _status.AppendText($"{DateTime.Now:HH:mm:ss} {message}{Environment.NewLine}");
            _status.SelectionStart = _status.TextLength;
            _status.ScrollToCaret();
            Application.DoEvents();
        }

        private static void OpenDirectory(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    }
}
