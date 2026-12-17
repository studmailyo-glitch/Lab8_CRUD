using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Lab8_CRUD
{
    public partial class Form1 : Form
    {
        private readonly string connectionString =
            @"Server=DESKTOP-S1P8NQA;Database=StudentDB;Trusted_Connection=True;TrustServerCertificate=True;";

        private int? selectedId;   // Id выбранного студента
        private bool isLoading;    // не реагировать на выбор строки во время загрузки

        private TextBox textBoxSearch;

        public Form1()
        {
            InitializeComponent();
            AddSearchBox();
        }

        // Поле поиска по ФИО
        private void AddSearchBox()
        {
            var label = new Label { Text = "Поиск по ФИО:", Left = 12, Top = 481, Width = 110 };
            textBoxSearch = new TextBox { Left = 130, Top = 478, Width = 320 };
            textBoxSearch.TextChanged += (s, e) =>
            {
                ApplySearch();
                ClearFields();
            };
            Controls.Add(label);
            Controls.Add(textBoxSearch);
        }

        private void ApplySearch()
        {
            var table = dataGridViewStudents.DataSource as DataTable;
            if (table == null) return;

            string text = textBoxSearch.Text.Trim().Replace("'", "''")
                .Replace("[", "").Replace("]", "").Replace("%", "").Replace("*", "");
            table.DefaultView.RowFilter = text.Length == 0 ? "" : $"FullName LIKE '%{text}%'";
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            RefreshData("Готово");
        }

        private void Form1_Shown(object sender, EventArgs e)
        {
            ClearFields();
        }

        // READ: загрузка таблицы и обновление счётчика
        private void RefreshData(string message)
        {
            isLoading = true;
            try
            {
                var table = new DataTable();
                using (var connection = new SqlConnection(connectionString))
                using (var adapter = new SqlDataAdapter(
                    "SELECT Id, FullName, Age, GroupName, AverageGrade FROM Students ORDER BY Id", connection))
                {
                    adapter.Fill(table);
                }

                dataGridViewStudents.DataSource = table;
                ApplySearch();
                dataGridViewStudents.Columns["Id"].HeaderText = "№";
                dataGridViewStudents.Columns["FullName"].HeaderText = "ФИО";
                dataGridViewStudents.Columns["Age"].HeaderText = "Возраст";
                dataGridViewStudents.Columns["GroupName"].HeaderText = "Группа";
                dataGridViewStudents.Columns["AverageGrade"].HeaderText = "Средний балл";

                labelStatus.Text = $"{message}. Всего студентов: {table.Rows.Count}";
            }
            catch (SqlException ex)
            {
                ShowError(ex);
            }
            finally
            {
                isLoading = false;
            }
            ClearFields();
        }

        // Данные выбранной строки переносятся в поля
        private void dataGridViewStudents_SelectionChanged(object sender, EventArgs e)
        {
            if (isLoading || dataGridViewStudents.SelectedRows.Count == 0) return;

            var row = dataGridViewStudents.SelectedRows[0];
            selectedId = Convert.ToInt32(row.Cells["Id"].Value);
            textBoxName.Text = row.Cells["FullName"].Value.ToString();
            numericAge.Value = Convert.ToDecimal(row.Cells["Age"].Value);
            textBoxGroup.Text = row.Cells["GroupName"].Value.ToString();
            object grade = row.Cells["AverageGrade"].Value;
            numericGrade.Value = grade == DBNull.Value ? 0 : Convert.ToDecimal(grade);
        }

        // CREATE
        private void buttonAdd_Click(object sender, EventArgs e)
        {
            if (!ValidateFields()) return;

            try
            {
                using (var connection = new SqlConnection(connectionString))
                {
                    connection.Open();

                    // Проверка: нет ли уже студента с таким ФИО
                    using (var check = new SqlCommand(
                        "SELECT COUNT(*) FROM Students WHERE FullName = @name", connection))
                    {
                        check.Parameters.AddWithValue("@name", textBoxName.Text.Trim());
                        if ((int)check.ExecuteScalar() > 0)
                        {
                            ShowWarning("Студент с таким ФИО уже есть.");
                            return;
                        }
                    }

                    using (var command = new SqlCommand(
                        "INSERT INTO Students (FullName, Age, GroupName, AverageGrade) " +
                        "VALUES (@name, @age, @group, @grade)", connection))
                    {
                        AddParameters(command);
                        command.ExecuteNonQuery();
                    }
                }
                RefreshData("Студент добавлен");
            }
            catch (SqlException ex)
            {
                ShowError(ex);
            }
        }

        // UPDATE
        private void buttonUpdate_Click(object sender, EventArgs e)
        {
            if (selectedId == null)
            {
                ShowWarning("Выберите студента в таблице.");
                return;
            }
            if (!ValidateFields()) return;

            try
            {
                using (var connection = new SqlConnection(connectionString))
                using (var command = new SqlCommand(
                    "UPDATE Students SET FullName = @name, Age = @age, GroupName = @group, " +
                    "AverageGrade = @grade WHERE Id = @id", connection))
                {
                    AddParameters(command);
                    command.Parameters.AddWithValue("@id", selectedId.Value);
                    connection.Open();
                    command.ExecuteNonQuery();
                }
                RefreshData("Данные обновлены");
            }
            catch (SqlException ex)
            {
                ShowError(ex);
            }
        }

        // DELETE
        private void buttonDelete_Click(object sender, EventArgs e)
        {
            if (selectedId == null)
            {
                ShowWarning("Выберите студента в таблице.");
                return;
            }

            var answer = MessageBox.Show($"Удалить студента «{textBoxName.Text}»?",
                "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;

            try
            {
                using (var connection = new SqlConnection(connectionString))
                using (var command = new SqlCommand("DELETE FROM Students WHERE Id = @id", connection))
                {
                    command.Parameters.AddWithValue("@id", selectedId.Value);
                    connection.Open();
                    command.ExecuteNonQuery();
                }
                RefreshData("Студент удалён");
            }
            catch (SqlException ex)
            {
                ShowError(ex);
            }
        }

        private void buttonClear_Click(object sender, EventArgs e)
        {
            ClearFields();
        }

        // Отмена несохранённых изменений: таблица загружается из БД заново
        private void buttonCancel_Click(object sender, EventArgs e)
        {
            RefreshData("Изменения отменены");
        }

        // Экспорт таблицы в CSV
        private void buttonExport_Click(object sender, EventArgs e)
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = "CSV файлы (*.csv)|*.csv";
                dialog.FileName = $"students_{DateTime.Now:yyyy-MM-dd}.csv";
                if (dialog.ShowDialog() != DialogResult.OK) return;

                var csv = new StringBuilder();
                var columns = dataGridViewStudents.Columns.Cast<DataGridViewColumn>().ToList();
                csv.AppendLine(string.Join(";", columns.Select(c => Quote(c.HeaderText))));

                foreach (DataGridViewRow row in dataGridViewStudents.Rows)
                    csv.AppendLine(string.Join(";",
                        columns.Select(c => Quote(Convert.ToString(row.Cells[c.Index].Value)))));

                try
                {
                    File.WriteAllText(dialog.FileName, csv.ToString(), new UTF8Encoding(true));
                    labelStatus.Text = $"Экспорт выполнен. Всего студентов: {dataGridViewStudents.Rows.Count}";
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ShowError(ex);
                }
            }
        }

        private static string Quote(string value)
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private bool ValidateFields()
        {
            if (string.IsNullOrWhiteSpace(textBoxName.Text))
            {
                ShowWarning("Введите ФИО.");
                return false;
            }
            if (string.IsNullOrWhiteSpace(textBoxGroup.Text))
            {
                ShowWarning("Введите группу.");
                return false;
            }
            return true;
        }

        private void AddParameters(SqlCommand command)
        {
            command.Parameters.AddWithValue("@name", textBoxName.Text.Trim());
            command.Parameters.AddWithValue("@age", (int)numericAge.Value);
            command.Parameters.AddWithValue("@group", textBoxGroup.Text.Trim());
            command.Parameters.AddWithValue("@grade", (double)numericGrade.Value);
        }

        private void ClearFields()
        {
            isLoading = true;
            dataGridViewStudents.ClearSelection();
            isLoading = false;

            selectedId = null;
            textBoxName.Clear();
            textBoxGroup.Clear();
            numericAge.Value = numericAge.Minimum;
            numericGrade.Value = numericGrade.Minimum;
        }

        private void ShowWarning(string text)
        {
            MessageBox.Show(text, "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ShowError(Exception ex)
        {
            labelStatus.Text = "Ошибка";
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
