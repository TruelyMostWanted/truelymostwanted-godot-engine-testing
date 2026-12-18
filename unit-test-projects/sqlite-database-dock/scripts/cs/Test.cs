using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.SqliteDatabaseDock;

/// <summary>Cases O6 and P4 of the SQLite Database dock (#878): the database file on disk against what SQLiteDatabase reports. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Path = "user://sqlite_database_dock_checks.db";
    private const string CreateSql = "CREATE TABLE items (id INTEGER NOT NULL, kind TEXT NOT NULL DEFAULT 'sword', weight REAL DEFAULT 1.5, data BLOB, PRIMARY KEY (kind, id))";

    protected override Task RunTests()
    {
        Remove();
        TestCreateTable();
        Remove();
        TestCreateInsertRetypeRead();
        Remove();
        return Task.CompletedTask;
    }

    private static void Remove()
    {
        DirAccess.RemoveAbsolute(Path);
        DirAccess.RemoveAbsolute(Path + "-journal");
        DirAccess.RemoveAbsolute(Path + "-wal");
        DirAccess.RemoveAbsolute(Path + "-shm");
    }

    private static string FileText() => FileAccess.GetFileAsBytes(Path).GetStringFromUtf8();

    private void TestCreateTable()
    {
        var db = new SQLiteDatabase();
        ExpectEqual(db.Open(Path), Error.Ok, "O6: open a new database");
        ExpectEqual(db.Execute(CreateSql), Error.Ok, "O6: create the table");
        var stored = db.Query("SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'items';");
        ExpectEqual(stored.Count, 1, "O6: sqlite_master holds the table");
        if (stored.Count == 1)
        {
            ExpectEqual((string)stored[0]["sql"], CreateSql, "O6: the stored CREATE TABLE is exactly the executed text");
        }
        Godot.Collections.Array<SQLiteColumn> columns = db.GetColumns("items");
        ExpectEqual(columns.Count, 4, "O6: four columns");
        if (columns.Count == 4)
        {
            ExpectEqual(columns[0].DeclaredType, "INTEGER", "O6: id type");
            Expect(columns[0].NotNull, "O6: id is NOT NULL");
            ExpectEqual(columns[1].DefaultValue, "'sword'", "O6: kind default");
            Expect(columns[1].NotNull, "O6: kind is NOT NULL");
            ExpectEqual(columns[2].DeclaredType, "REAL", "O6: weight type");
            ExpectEqual(columns[2].DefaultValue, "1.5", "O6: weight default");
            Expect(!columns[2].NotNull, "O6: weight allows NULL");
            ExpectEqual(columns[3].Affinity, SQLiteColumn.AffinityEnum.Blob, "O6: data is BLOB");
            ExpectEqual(columns[1].PrimaryKeyIndex * 10 + columns[0].PrimaryKeyIndex, 12, "O6: composite key order is kind, id");
        }
        db.Close();
        byte[] bytes = FileAccess.GetFileAsBytes(Path);
        ExpectEqual(System.Text.Encoding.ASCII.GetString(bytes, 0, 15), "SQLite format 3", "O6: the file starts with the SQLite header");
        Expect(FileText().Contains(CreateSql), "O6: the CREATE TABLE text is in the file bytes");
    }

    private void TestCreateInsertRetypeRead()
    {
        var db = new SQLiteDatabase();
        ExpectEqual(db.Open(Path), Error.Ok, "P4: open a new database");
        ExpectEqual(db.Execute("CREATE TABLE items (id INTEGER PRIMARY KEY, name TEXT NOT NULL, weight REAL)"), Error.Ok, "P4: create the table");
        ExpectEqual(db.BeginTransaction(), Error.Ok, "P4: begin a transaction");
        var rowsToInsert = new (int Id, string Name, double Weight)[] { (1, "bow", 1.5), (2, "axe", 4.0), (3, "staff", 2.25) };
        foreach (var row in rowsToInsert)
        {
            var parameters = new Godot.Collections.Array { row.Id, row.Name, row.Weight };
            ExpectEqual(db.Execute("INSERT INTO items (id, name, weight) VALUES (?, ?, ?)", parameters), Error.Ok, $"P4: insert {row.Name}");
        }
        ExpectEqual(db.Commit(), Error.Ok, "P4: commit");
        ExpectEqual(db.GetRowCount("items"), 3L, "P4: three rows");
        ExpectEqual(db.BeginTransaction(), Error.Ok, "P4: begin the retype");
        ExpectEqual(db.Execute("CREATE TABLE items_new (id INTEGER PRIMARY KEY, name TEXT NOT NULL, weight TEXT)"), Error.Ok, "P4: create the new table");
        ExpectEqual(db.Execute("INSERT INTO items_new SELECT id, name, CAST(weight AS TEXT) FROM items"), Error.Ok, "P4: copy the rows");
        ExpectEqual(db.Execute("DROP TABLE items"), Error.Ok, "P4: drop the old table");
        ExpectEqual(db.Execute("ALTER TABLE items_new RENAME TO items"), Error.Ok, "P4: rename the new table");
        ExpectEqual(db.Commit(), Error.Ok, "P4: commit the retype");
        var live = db.Query("SELECT id, name, weight FROM items ORDER BY id");
        db.Close();

        var reader = new SQLiteDatabase();
        ExpectEqual(reader.Open(Path, SQLiteDatabase.OpenMode.ReadOnly), Error.Ok, "P4: open the file again, read-only");
        var rows = reader.Query("SELECT id, name, weight FROM items ORDER BY id");
        ExpectEqual(rows.Count, 3, "P4: the file holds three rows");
        ExpectEqual(Json.Stringify(rows), Json.Stringify(live), "P4: the rows read from the file equal the rows read before closing");
        if (rows.Count == 3)
        {
            ExpectEqual((string)rows[1]["name"], "axe", "P4: the second name");
            ExpectEqual((string)rows[2]["weight"], "2.25", "P4: the retyped value is text");
            ExpectEqual((string)rows[1]["weight"], "4.0", "P4: the retyped whole number is text");
        }
        Godot.Collections.Array<SQLiteColumn> columns = reader.GetColumns("items");
        ExpectEqual(columns[2].DeclaredType, "TEXT", "P4: the column type is TEXT after the retype");
        ExpectEqual(string.Join(",", reader.GetTableNames()), "items", "P4: only the rebuilt table is left");
        reader.Close();
        Expect(FileText().Contains("staff"), "P4: the row text is in the file bytes");
    }
}
