namespace DesktopPet.PackTool;

public static class PackToolProgram
{
    public static int Main(string[] args)
    {
        var code = PackToolCli.Run(args, Console.Out, Console.Error);
        // A folder dropped on the exe opens its own console window: keep it open until the author has read it.
        if (PackToolCli.IsDragAndDrop(args) && !Console.IsInputRedirected)
        {
            Console.Out.WriteLine("Press Enter to close");
            Console.ReadLine();
        }
        return code;
    }
}
