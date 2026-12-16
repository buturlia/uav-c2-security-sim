namespace Aeromonitoring.Wpf;

public class RoutePointEditorViewModel : ObservableObject
{
    private int number;
    private string x = "";
    private string y = "";
    private string altitude = "";

    public int Number
    {
        get => number;
        set => SetProperty(ref number, value);
    }

    public string X
    {
        get => x;
        set => SetProperty(ref x, value);
    }

    public string Y
    {
        get => y;
        set => SetProperty(ref y, value);
    }

    public string Altitude
    {
        get => altitude;
        set => SetProperty(ref altitude, value);
    }

    public override string ToString()
    {
        return $"Точка {Number}";
    }
}
