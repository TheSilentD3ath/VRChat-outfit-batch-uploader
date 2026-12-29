using System.Linq;
using System.Threading.Tasks;

namespace ShiroTools.Tests
{
    internal static class Program
    {
        private static Task<int> Main(string[] args) => TestRunner.RunAll(args.FirstOrDefault());
    }
}
