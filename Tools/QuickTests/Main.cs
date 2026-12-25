// The standalone entry of Tools/quick-tests.sh: runs FPSKit.EditorTools.QuickTestKit over the groups compiled beside it, printing to the
// console. Exit code = the number of failures (capped), 0 when all pass.
public static class QuickTestsMain
{
    public static int Main(string[] args)
    {
        int fails = FPSKit.EditorTools.QuickTestKit.Run(args.Length > 0 ? args[0] : "", m => System.Console.WriteLine(m));
        return System.Math.Min(fails, 100);
    }
}
