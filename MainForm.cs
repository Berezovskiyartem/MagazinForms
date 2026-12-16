using System.Data;
using Microsoft.Data.SqlClient;

namespace MagazinForms;


public class MainForm : Form
{
    
    public const string ConnStr =
        @"Server=(localdb)\MSSQLLocalDB;Database=Magazin;Integrated Security=True;TrustServerCertificate=True";

    public MainForm()
    {
        Text = "Магазин бытовой техники — учёт продукции";
        Width = 1150;
        Height = 650;
        StartPosition = FormStartPosition.CenterScreen;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        Controls.Add(tabs);

        try
        {
            tabs.TabPages.Add(new ProductTab());                       
            tabs.TabPages.Add(new TableTab("Продажи", "Продажи"));
            tabs.TabPages.Add(new TableTab("Сотрудники", "Сотрудники"));
            tabs.TabPages.Add(new TableTab("Наименование", "Наименование"));
            tabs.TabPages.Add(new TableTab("Бренд", "Бренд"));
            tabs.TabPages.Add(new TableTab("Цвет", "Цвет"));
            tabs.TabPages.Add(new TableTab("Страна", "Страна"));
            tabs.TabPages.Add(new TableTab("Энергокласс", "Энергокласс"));
            tabs.TabPages.Add(new SalesTab());
            tabs.TabPages.Add(new QueryTab());
            tabs.TabPages.Add(new ReportsTab());
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось подключиться к базе Magazin:\n\n" + ex.Message,
                "Ошибка подключения", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}


public class TableTab : TabPage
{
    protected readonly DataTable Table = new();
    protected readonly BindingSource Source = new();
    protected readonly DataGridView Grid = new();
    protected readonly BindingNavigator Navigator;
    private readonly SqlDataAdapter _adapter;

    public TableTab(string title, string tableName)
    {
        Text = title;

        _adapter = new SqlDataAdapter($"SELECT * FROM [{tableName}]", MainForm.ConnStr)
        {
            MissingSchemaAction = MissingSchemaAction.AddWithKey   // подтянуть первичные ключи
        };
        var builder = new SqlCommandBuilder(_adapter);             // команды INSERT/UPDATE/DELETE
        _adapter.Fill(Table);
        Source.DataSource = Table;

        Grid.Dock = DockStyle.Fill;
        Grid.DataSource = Source;
        Grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
        Grid.AllowUserToAddRows = true;

        Navigator = new BindingNavigator(true) { BindingSource = Source, Dock = DockStyle.Top };
        var save = new ToolStripButton("Сохранить") { DisplayStyle = ToolStripItemDisplayStyle.Text };
        save.Click += (_, _) => SaveChanges();
        Navigator.Items.Add(new ToolStripSeparator());
        Navigator.Items.Add(save);

        
        Controls.Add(Grid);
        Controls.Add(Navigator);
    }

    protected void SaveChanges()
    {
        try
        {
            Grid.EndEdit();
            Source.EndEdit();
            _adapter.Update(Table);
            MessageBox.Show("Изменения сохранены в базе данных.", "Готово",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось сохранить изменения:\n\n" + ex.Message,
                "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}


public class ProductTab : TableTab
{
    private readonly PictureBox _picture = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
    private readonly Label _caption = new()
    {
        Dock = DockStyle.Top, Height = 40, TextAlign = ContentAlignment.MiddleCenter,
        Font = new Font("Segoe UI", 12, FontStyle.Bold)
    };
    private readonly Dictionary<int, string> _names = new();

    public ProductTab() : base("Товар", "Товар")
    {
        
        var names = new DataTable();
        new SqlDataAdapter("SELECT [Код_наименования], [Наименование] FROM [Наименование]", MainForm.ConnStr).Fill(names);
        foreach (DataRow r in names.Rows)
            _names[Convert.ToInt32(r[0])] = r[1].ToString();

        var panel = new Panel { Dock = DockStyle.Right, Width = 360 };
        panel.Controls.Add(_picture);
        panel.Controls.Add(_caption);
        Controls.Add(panel);
        panel.BringToFront();                 
        Grid.BringToFront();

        Source.CurrentChanged += (_, _) => ShowPicture();
        Grid.CellStateChanged += (_, _) => ShowPicture();
        ShowPicture();
    }

    private void ShowPicture()
    {
        if (Source.Current is not DataRowView row) { _picture.Image = null; _caption.Text = ""; return; }
        if (row["Код_наименования"] is DBNull) { _picture.Image = null; _caption.Text = ""; return; }

        int code = Convert.ToInt32(row["Код_наименования"]);
        _caption.Text = _names.TryGetValue(code, out var n) ? n : "";

        
        string path = Path.Combine(AppContext.BaseDirectory, "Images", code + ".bmp");
        var old = _picture.Image;
        _picture.Image = null;
        old?.Dispose();
        if (File.Exists(path))
        {
            using var img = Image.FromFile(path);   
            _picture.Image = new Bitmap(img);
        }
    }
}
