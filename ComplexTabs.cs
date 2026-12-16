using System.Data;
using Microsoft.Data.SqlClient;

namespace MagazinForms;

/// <summary>Многотабличный запрос: продажи со всеми свойствами товара в явном виде (без числовых кодов).</summary>
public static class Queries
{
    public const string SalesFull = @"SELECT p.[Код_продажи]  AS [№ продажи],
       p.[Дата],
       n.[Наименование]  AS [Товар],
       b.[Бренд],
       c.[Цвет],
       s.[Страна_производитель] AS [Страна],
       e.[Энергокласс],
       t.[Гарантия_лет]  AS [Гарантия, лет],
       t.[Мощность_Вт]   AS [Мощность, Вт],
       p.[Цена_руб]      AS [Цена, руб.],
       p.[Количество_на_складе_шт] AS [На складе, шт.],
       m.[Фамилия] + N' ' + m.[Имя] AS [Сотрудник]
FROM [Продажи] p
JOIN [Товар] t        ON t.[Код_товара] = p.[Товар]
JOIN [Наименование] n ON n.[Код_наименования] = t.[Код_наименования]
JOIN [Бренд] b        ON b.[Код_бренда] = t.[Код_бренда]
JOIN [Цвет] c         ON c.[Код_цвета] = t.[Код_цвета]
JOIN [Страна] s       ON s.[Код_страны] = t.[Код_страны]
JOIN [Энергокласс] e  ON e.[Код_энергокласса] = t.[Код_энергокласса]
JOIN [Сотрудники] m   ON m.[Код_сотрудника] = p.[Код_сотрудника]
ORDER BY p.[Код_продажи]";
}

/// <summary>Сложная форма: продажи товаров, данные берутся из 7 связанных таблиц.</summary>
public class SalesTab : TabPage
{
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
    private readonly BindingSource _source = new();
    private readonly Label _info = new() { Dock = DockStyle.Bottom, Height = 28, TextAlign = ContentAlignment.MiddleLeft };

    public SalesTab()
    {
        Text = "Продажи (полная форма)";
        _grid.DataSource = _source;

        var nav = new BindingNavigator(true) { BindingSource = _source, Dock = DockStyle.Top };
        var refresh = new ToolStripButton("Обновить") { DisplayStyle = ToolStripItemDisplayStyle.Text };
        refresh.Click += (_, _) => Reload();
        nav.Items.Add(new ToolStripSeparator());
        nav.Items.Add(refresh);

        Controls.Add(_grid);
        Controls.Add(_info);
        Controls.Add(nav);
        Reload();
    }

    private void Reload()
    {
        var table = new DataTable();
        new SqlDataAdapter(Queries.SalesFull, MainForm.ConnStr).Fill(table);
        _source.DataSource = table;
        decimal total = 0;
        foreach (DataRow r in table.Rows) total += Convert.ToDecimal(r["Цена, руб."]);
        _info.Text = $"  Продаж: {table.Rows.Count}    Общая сумма: {total:N0} руб.";
    }
}

/// <summary>Кнопка обработки текста запроса: ввод и редактирование SQL, выполнение, вывод результата.</summary>
public class QueryTab : TabPage
{
    private readonly TextBox _sql = new()
    {
        Dock = DockStyle.Top, Height = 190, Multiline = true, ScrollBars = ScrollBars.Both,
        Font = new Font("Consolas", 10), AcceptsReturn = true, AcceptsTab = true, WordWrap = false
    };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells };
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 28, TextAlign = ContentAlignment.MiddleLeft };

    public QueryTab()
    {
        Text = "SQL-запрос";
        _sql.Text = Queries.SalesFull;

        var panel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6) };
        var run = new Button { Text = "Выполнить запрос", Width = 160, Height = 30 };
        var example = new Button { Text = "Вернуть пример", Width = 140, Height = 30 };
        var hint = new Label { Text = "Введите или отредактируйте запрос. SELECT выводит таблицу; INSERT/UPDATE/DELETE изменяют данные.",
            AutoSize = true, Padding = new Padding(10, 8, 0, 0) };
        run.Click += (_, _) => Execute();
        example.Click += (_, _) => _sql.Text = Queries.SalesFull;
        panel.Controls.AddRange(new Control[] { run, example, hint });

        // Fill первым, затем элементы с Dock=Top/Bottom (нижний порядок: поле запроса ниже кнопок)
        Controls.Add(_grid);
        Controls.Add(_status);
        Controls.Add(_sql);
        Controls.Add(panel);
        Execute();
    }

    private void Execute()
    {
        string text = _sql.Text.Trim();
        if (text.Length == 0) { _status.Text = "  Запрос пустой."; return; }
        try
        {
            bool isSelect = text.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
                         || text.StartsWith("WITH", StringComparison.OrdinalIgnoreCase);
            if (isSelect)
            {
                var table = new DataTable();
                new SqlDataAdapter(text, MainForm.ConnStr).Fill(table);
                _grid.DataSource = table;
                _status.Text = $"  Получено строк: {table.Rows.Count}";
            }
            else
            {
                using var conn = new SqlConnection(MainForm.ConnStr);
                using var cmd = new SqlCommand(text, conn);
                conn.Open();
                int n = cmd.ExecuteNonQuery();
                _grid.DataSource = null;
                _status.Text = $"  Запрос выполнен. Затронуто строк: {n}";
            }
        }
        catch (Exception ex)
        {
            _status.Text = "  Ошибка в запросе";
            MessageBox.Show(ex.Message, "Ошибка SQL", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
