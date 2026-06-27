namespace Core.Entities.Concrete;

public class Language : DocumentDbEntity
{
    public string Name { get; set; }
    public string Code { get; set; }
}