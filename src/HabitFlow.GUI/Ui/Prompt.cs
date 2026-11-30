namespace HabitFlow.GUI.Ui;

/// <summary>Hộp nhập một giá trị (tạo nhanh danh mục, đặt lại mật khẩu).</summary>
public static class Prompt
{
    public static string? Ask(IWin32Window owner, string title, string label, bool password = false)
    {
        using var form = new Form
        {
            Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false, MinimizeBox = false, ClientSize = new Size(380, 140), Font = Theme.Body, BackColor = Theme.Surface,
            AutoScaleMode = AutoScaleMode.Dpi,
        };
        var input = Theme.TextBox(340, password);
        var ok = Theme.PrimaryButton("Đồng ý");
        ok.DialogResult = DialogResult.OK;
        var cancel = Theme.SecondaryButton("Hủy");
        cancel.DialogResult = DialogResult.Cancel;
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Width = 340, AutoSize = true, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.AddRange([ok, cancel]);
        var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 12), WrapContents = false };
        layout.Controls.AddRange([Theme.FieldLabel(label), input, buttons]);
        form.Controls.Add(layout);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        return form.ShowDialog(owner) == DialogResult.OK ? input.Text : null;
    }
}
