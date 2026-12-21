using System.Globalization;
using System.Text;
using System.Text.Json;
using CardAudit;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.OutputEncoding = Encoding.UTF8;
return Cli.Run(args, Console.Out, Console.Error);

namespace CardAudit
{
    public static class Cli
    {
        const string Help = """
            CardAudit · 离线定价与挂单复核
              CardAudit [audit] <orders.csv|events.tsv> [--json]
              CardAudit plan <yyyy-MM-dd> <history.csv> [--price auto|market|peak] [--days N] [--json]
            金额以人民币计算。退出码 0 正常，1 输入错误，2 有待核查项。
            """;

        public static int Run(string[] args, TextWriter output, TextWriter error)
        {
            if (args is ["--help" or "-h"])
            {
                output.WriteLine(Help);
                return 0;
            }
            bool json = args.LastOrDefault() == "--json";
            if (json) args = args[..^1];
            bool plan = args is ["plan", _, _, ..];
            if (!plan && args is not ([_] or ["audit", _]))
            {
                error.WriteLine(Help);
                return 1;
            }
            try
            {
                PriceRule? strategy = null;
                if (plan)
                {
                    try { strategy = PriceRule.Parse(args[3..]); }
                    catch (ArgumentException ex) { throw new InvalidDataException(ex.Message); }
                }
                string path = plan ? args[2] : args[^1];
                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension != ".csv" && (plan || extension != ".tsv"))
                    throw new InvalidDataException("请检查输入文件扩展名");
                using var input = new StreamReader(path, new UTF8Encoding(false, true), false);
                if (input.Peek() == 0xfeff) input.Read();
                if (plan)
                {
                    var result = Pricing.Read(input, Pricing.Date(args[1]), strategy);
                    if (json) output.WriteLine(JsonSerializer.Serialize(result));
                    else result.Write(output);
                    return result.ExitCode;
                }
                var audit = Import.Read(input, extension == ".csv").Audit();
                if (json) output.WriteLine(JsonSerializer.Serialize(audit));
                else audit.Write(output);
                return audit.ExitCode;
            }
            catch (InvalidDataException ex) { error.WriteLine(ex.Message); }
            catch (DecoderFallbackException) { error.WriteLine("输入必须为 UTF-8"); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                error.WriteLine("文件读写失败，请检查路径和权限");
            }
            return 1;
        }
    }
}
