namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Models.Crud;

public sealed record CrudPage(
    string Title,
    string ItemName,
    string KeyField,
    string EditorPartial,
    IReadOnlyList<CrudColumn> Columns,
    string? DeleteNote = null,
    bool HasLookups = false);

public sealed record CrudColumn(string Field, string Label, string? Format = null, bool ShowInTable = true);
