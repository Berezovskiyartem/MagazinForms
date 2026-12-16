using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;

namespace MagazinForms;

/// <summary>Форма генерации отчётов: по продажам, по сотрудникам, маркетинговый (общий).</summary>
public class ReportsTab : TabPage
{
    private readonly DateTimePicker _from = new() { Format = DateTimePickerFormat.Short, Width = 110, Value = new DateTime(2026, 10, 1) };
    private readonly DateTimePicker _to   = new() { Format = DateTimePickerFormat.Short, Width = 110, Value = new DateTime(2026, 12, 31) };
    private readonly Label _title = new()
    {
        Dock = DockStyle.Top, Height = 34, TextAlign = ContentAlignment.MiddleLeft,
        Font = new Font("Segoe UI", 13, FontStyle.Bold), Padding = new Padding(8, 0, 0, 0)
    };
    private readonly Label _summary = new()
    {
        Dock = DockStyle.Top, Height = 90, Padding = new Padding(8, 0, 0, 0), Font = new Font("Segoe UI", 10)
    };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells
    };
    private DataTable _current;
    private string _currentName = "report";

    // Общая часть FROM для запросов по продажам
    private const string SalesJoin = @"
FROM [Продажи] p
JOIN [Товар] t        ON t.[Код_товара] = p.[Товар]
JOIN [Наименование] n ON n.[Код_наименования] = t.[Код_наименования]
JOIN [Бренд] b        ON b.[Код_бренда] = t.[Код_бренда]
JOIN [Цвет] c         ON c.[Код_цвета] = t.[Код_цвета]
JOIN [Сотрудники] m   ON m.[Код_сотрудника] = p.[Код_сотрудника]";

    public ReportsTab()
    {
        Text = "Отчёты";

        var panel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(6) };
        var bSales = new Button { Text = "Отчёт по продажам", Width = 170, Height = 30 };
        var bStaff = new Button { Text = "Отчёт по сотрудникам", Width = 190, Height = 30 };
        var bMarket = new Button { Text = "Маркетинговый отчёт", Width = 180, Height = 30 };
        var bExport = new Button { Text = "Сохранить в CSV", Width = 150, Height = 30 };

        // обработчики событий нажатия кнопок
        bSales.Click += (_, _) => ReportSales();
        bStaff.Click += (_, _) => ReportEmployees();
        bMarket.Click += (_, _) => ReportMarketing();
        bExport.Click += (_, _) => ExportCsv();

        panel.Controls.Add(new Label { Text = "Период с:", AutoSize = true, Padding = new Padding(0, 8, 0, 0) });
        panel.Controls.Add(_from);
        panel.Controls.Add(new Label { Text = "по:", AutoSize = true, Padding = new Padding(0, 8, 0, 0) });
        panel.Controls.Add(_to);
        panel.Controls.AddRange(new Control[] { bSales, bStaff, bMarket, bExport });

        // Fill первым, затем элементы Dock=Top (последний добавленный окажется выше всех)
        Controls.Add(_grid);
        Controls.Add(_summary);
        Controls.Add(_title);
        Controls.Add(panel);

        _title.Text = "Выберите отчёт и период, затем нажмите кнопку";
    }

    // ---------- вспомогательные процедуры ----------

    private DataTable Run(string sql)
    {
        var table = new DataTable();
        using var cmd = new SqlCommand(sql, new SqlConnection(MainForm.ConnStr));
        cmd.Parameters.Add("@d1", SqlDbType.Date).Value = _from.Value.Date;
        cmd.Parameters.Add("@d2", SqlDbType.Date).Value = _to.Value.Date;
        new SqlDataAdapter(cmd).Fill(table);
        return table;
    }

    private string Scalar(string sql)
    {
        using var conn = new SqlConnection(MainForm.ConnStr);
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@d1", SqlDbType.Date).Value = _from.Value.Date;
        cmd.Parameters.Add("@d2", SqlDbType.Date).Value = _to.Value.Date;
        conn.Open();
        var v = cmd.ExecuteScalar();
        return v == null || v is DBNull ? "—" : v.ToString();
    }

    private string Period() => $"{_from.Value:dd.MM.yyyy} – {_to.Value:dd.MM.yyyy}";

    private void Show(string title, string fileName, DataTable table, string summary)
    {
        _title.Text = $"{title} ({Period()})";
        _summary.Text = summary;
        _grid.DataSource = table;
        _current = table;
        _currentName = fileName;
    }

    private bool PeriodOk()
    {
        if (_from.Value.Date <= _to.Value.Date) return true;
        MessageBox.Show("Дата начала периода позже даты окончания.", "Период", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    // ---------- отчёт по продажам ----------
    private void ReportSales()
    {
        if (!PeriodOk()) return;
        try
        {
            var t = Run(@"SELECT p.[Дата], n.[Наименование] AS [Товар], b.[Бренд], c.[Цвет],
       p.[Цена_руб] AS [Цена, руб.], m.[Фамилия] + N' ' + m.[Имя] AS [Сотрудник]" + SalesJoin + @"
WHERE p.[Дата] BETWEEN @d1 AND @d2
ORDER BY p.[Дата], p.[Код_продажи]");
            decimal sum = 0;
            foreach (DataRow r in t.Rows) sum += Convert.ToDecimal(r["Цена, руб."]);
            string avg = t.Rows.Count > 0 ? (sum / t.Rows.Count).ToString("N0") : "0";
            Show("Отчёт по продажам", "otchet_prodazhi", t,
                $"Количество продаж: {t.Rows.Count}\nОбщая сумма: {sum:N0} руб.\nСредняя цена продажи: {avg} руб.");
        }
        catch (Exception ex) { Error(ex); }
    }

    // ---------- отчёт по сотрудникам ----------
    private void ReportEmployees()
    {
        if (!PeriodOk()) return;
        try
        {
            var t = Run(@"SELECT m.[Фамилия] + N' ' + m.[Имя] AS [Сотрудник],
       COUNT(p.[Код_продажи])           AS [Продаж, шт.],
       ISNULL(SUM(p.[Цена_руб]), 0)     AS [Сумма, руб.],
       ISNULL(AVG(p.[Цена_руб]), 0)     AS [Средний чек, руб.],
       ISNULL(MAX(p.[Цена_руб]), 0)     AS [Максимальная продажа, руб.]
FROM [Сотрудники] m
LEFT JOIN [Продажи] p ON p.[Код_сотрудника] = m.[Код_сотрудника] AND p.[Дата] BETWEEN @d1 AND @d2
GROUP BY m.[Код_сотрудника], m.[Фамилия], m.[Имя]
ORDER BY [Сумма, руб.] DESC");
            long cnt = 0; decimal sum = 0;
            foreach (DataRow r in t.Rows) { cnt += Convert.ToInt64(r["Продаж, шт."]); sum += Convert.ToDecimal(r["Сумма, руб."]); }
            string best = t.Rows.Count > 0 ? t.Rows[0]["Сотрудник"].ToString() : "—";
            Show("Отчёт по сотрудникам", "otchet_sotrudniki", t,
                $"Сотрудников: {t.Rows.Count}\nВсего продаж: {cnt} на сумму {sum:N0} руб.\nЛучший сотрудник по выручке: {best}");
        }
        catch (Exception ex) { Error(ex); }
    }

    // ---------- маркетинговый (общий) отчёт ----------
    private void ReportMarketing()
    {
        if (!PeriodOk()) return;
        try
        {
            var t = Run(@"SELECT n.[Наименование] AS [Категория товара],
       COUNT(*)                               AS [Продано, шт.],
       SUM(p.[Цена_руб])                      AS [Выручка, руб.],
       CAST(100.0 * SUM(p.[Цена_руб]) / SUM(SUM(p.[Цена_руб])) OVER () AS DECIMAL(5,1)) AS [Доля выручки, %],
       AVG(p.[Цена_руб])                      AS [Средняя цена, руб.]" + SalesJoin + @"
WHERE p.[Дата] BETWEEN @d1 AND @d2
GROUP BY n.[Наименование]
ORDER BY [Выручка, руб.] DESC");

            string topBrand = Scalar(@"SELECT TOP 1 b.[Бренд]" + SalesJoin + @"
WHERE p.[Дата] BETWEEN @d1 AND @d2 GROUP BY b.[Бренд] ORDER BY SUM(p.[Цена_руб]) DESC");
            string topColor = Scalar(@"SELECT TOP 1 c.[Цвет]" + SalesJoin + @"
WHERE p.[Дата] BETWEEN @d1 AND @d2 GROUP BY c.[Цвет] ORDER BY COUNT(*) DESC");
            string stock = Scalar(@"SELECT SUM(p.[Цена_руб] * p.[Количество_на_складе_шт]) FROM [Продажи] p");

            decimal sum = 0; long cnt = 0;
            foreach (DataRow r in t.Rows) { sum += Convert.ToDecimal(r["Выручка, руб."]); cnt += Convert.ToInt64(r["Продано, шт."]); }
            string top = t.Rows.Count > 0 ? t.Rows[0]["Категория товара"].ToString() : "—";
            Show("Маркетинговый отчёт", "marketingovyj_otchet", t,
                $"Всего продаж: {cnt}, выручка: {sum:N0} руб.\nЛидер по выручке: категория «{top}», бренд {topBrand}\n" +
                $"Самый популярный цвет: {topColor}\nСтоимость остатков на складе: {(decimal.TryParse(stock, out var s) ? s.ToString("N0") : stock)} руб.");
        }
        catch (Exception ex) { Error(ex); }
    }

    // ---------- сохранение отчёта в CSV (открывается в Excel) ----------
    private void ExportCsv()
    {
        if (_current == null) { MessageBox.Show("Сначала сформируйте отчёт.", "Нет данных"); return; }
        using var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = _currentName + ".csv" };
        if (dlg.ShowDialog() != DialogResult.OK) return;

        var sb = new StringBuilder();
        sb.AppendLine(string.Join(";", _current.Columns.Cast<DataColumn>().Select(c => Esc(c.ColumnName))));
        foreach (DataRow row in _current.Rows)
            sb.AppendLine(string.Join(";", row.ItemArray.Select(v => Esc(v is DateTime d ? d.ToString("dd.MM.yyyy") : v?.ToString()))));
        File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
        MessageBox.Show("Отчёт сохранён.", "Готово");
    }

    private static string Esc(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

    private static void Error(Exception ex) =>
        MessageBox.Show(ex.Message, "Ошибка при формировании отчёта", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
