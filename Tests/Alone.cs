using CityGen;

/// <summary>Runs something on a thread that does all work itself, as the one in a browser.</summary>
static class Alone
{
    public static Task<T> Run<T>(Func<T> what) => Task.Factory.StartNew(() =>
    {
        Beside.BeAlone();
        return what();
    }, TaskCreationOptions.LongRunning);
}
