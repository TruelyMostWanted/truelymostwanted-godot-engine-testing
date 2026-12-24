using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.SqliteDatabaseDock;

/// <summary>Cases O6 and P4 of the SQLite Database dock (#878): the database file on disk against what SQLiteDatabase reports. REQ-7 and REQ-9 of the Create Table window (#1627): the table made from a class. Same tests as scripts/gd/Test.gd.</summary>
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
        TestOwnProperties();
        TestSaveIntoClassTable();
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

    // The columns saving an empty list of swords makes: `name type`, sorted.
    private string GetSwordColumns(SQLiteOptions options)
    {
        var db = new SQLiteDatabase();
        db.Open(path: ":memory:");
        var result = SQLiteSerializer.TrySerializeToTable(db: db, table: "swords", value: new Godot.Collections.Array<Sword>(), options: options);
        Expect(result.IsOk(), "REQ-7: an empty list makes the table");
        var names = new List<string>();
        foreach (SQLiteColumn column in db.GetColumns("swords"))
        {
            names.Add($"{column.Name} {column.DeclaredType}");
        }
        names.Sort(string.CompareOrdinal);
        db.Close();
        return string.Join(", ", names);
    }

    // REQ-7: all properties, or only those of the chosen class.
    private void TestOwnProperties()
    {
        var options = SQLiteOptions.CreateFromProjectSettings();
        ExpectEqual(GetSwordColumns(options), "id INTEGER, kind TEXT enum, name TEXT, pos.x REAL vector2, pos.y REAL vector2, sharp INTEGER bool, shop_id INTEGER", "REQ-7: with inherited properties");
        options.Mapping.Selection = new PropertySelection { Properties = ["shop_id", "kind", "sharp", "pos"] };
        ExpectEqual(GetSwordColumns(options), "kind TEXT enum, pos.x REAL vector2, pos.y REAL vector2, sharp INTEGER bool, shop_id INTEGER", "REQ-7: only the properties of Sword");
    }

    // REQ-9: an object saves into the unchanged table made from its class.
    private void TestSaveIntoClassTable()
    {
        var db = new SQLiteDatabase();
        db.Open(path: ":memory:");
        ExpectEqual(db.Execute("CREATE TABLE swords (shop_id INTEGER, kind TEXT enum, sharp INTEGER bool, \"pos.x\" REAL vector2, \"pos.y\" REAL vector2, id INTEGER PRIMARY KEY NOT NULL, name TEXT);"), Error.Ok, "REQ-9: create the table");
        var sword = new Sword { Id = 1, Name = "Dawn", Kind = Sword.KindType.Axe, Sharp = true, Pos = new Vector2(1, 2) };
        var result = SQLiteSerializer.TrySerializeToTable(db: db, table: "swords", value: new Godot.Collections.Array<Sword> { sword });
        Expect(result.IsOk(), "REQ-9: saving gives no error");
        ExpectEqual(result.GetWarnings().Length, 0, "REQ-9: saving gives no warning");
        ExpectEqual(db.GetColumnCount("swords"), 7, "REQ-9: no column is added");
        var rows = db.Query("SELECT * FROM swords;");
        ExpectEqual(rows.Count, 1, "REQ-9: one row");
        if (rows.Count == 1)
        {
            ExpectEqual((string)rows[0]["kind"], "axe", "REQ-9: the enum is its name");
            ExpectEqual((int)rows[0]["sharp"], 1, "REQ-9: the bool is 1");
            ExpectEqual((double)rows[0]["pos.y"], 2.0, "REQ-9: the Vector2 is in two columns");
        }
        db.Close();
    }
}

/// <summary>The base class of the checks REQ-7 and REQ-9.</summary>
public partial class BaseItem : Resource
{
    [Export] public int Id { get; set; }
    [Export] public string Name { get; set; }
}

/// <summary>The class a table is made from.</summary>
public partial class Sword : BaseItem
{
    public enum KindType { Blade, Axe }
    [Export] public int ShopId { get; set; }
    [Export] public KindType Kind { get; set; }
    [Export] public bool Sharp { get; set; }
    [Export] public Vector2 Pos { get; set; }
}
