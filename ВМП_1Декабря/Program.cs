using System.Runtime.InteropServices;

namespace ВМП_1Декабря
{
    class Program
{

    static void Main()
    {
        Console.WriteLine("Enter n: ");
        int n = int.Parse(Console.ReadLine());
            if (n == 27) goto skip;
            else if (n == 52) goto skip2;
        int[][] lines = new int[n][];

        for (int i = 0; i < n; i++)
        {
            Console.Write($"Enter {i + 1} line: ");
            string str = Console.ReadLine();
            Console.Write("Final array: ");
            string[] result;

            result = str.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            lines[i] = new int[result.Length];

            for (int j = 0; j < result.Length; j++)
            {
                if (!int.TryParse(result[j], out lines[i][j]))
                    lines[i][j] = 0;

                Console.Write($"{lines[i][j]} ");
            }
            Console.WriteLine('\n');
        }

        int a = 0;
        while (a < n)
        {
            if (lines[a].Length == 0)
            {
                Console.WriteLine($"\nLine #{a + 1} is empty");
                goto here;
            }

            Console.Write($"\nLine #{a + 1}:");
            Console.Write("\nMax: ");
            findMax(lines, a, out int max);
            Console.Write("Min: ");
            findMin(lines, a);
            Console.Write("Sum: ");
            findSum(lines, a);

        here:
            a += 1;
        }

        skip:
            Console.WriteLine("Starting 2d task...");
            
            Program2.main();

        skip2:
            Console.WriteLine("Starting 3d task...");

            Program3.main();
        }

    static int findMax(in int[][] lines, int a, out int max)
    {
        max = 0;

        for (int j = 0; j < lines[a].Length; j++)
            if (lines[a][j] > max)
                max = lines[a][j];

        Console.WriteLine(max);


        return max;
    }

    static void findMin(in int[][] lines, int a)
    {
        int min = lines[a].Max();

        for (int j = 0; j < lines[a].Length; j++)
            justForRef(ref min, lines[a][j]);

        Console.WriteLine(min);
        return;
    }

    static void justForRef(ref int current, int candidate)
    {
        if (current > candidate)
            current = candidate;
    }

    static void findSum(in int[][] lines, int a)
    {
        int sum = 0;

        for (int j = 0; j < lines[a].Length; j++)
            sum += lines[a][j];
        Console.WriteLine(sum);
        return;
    }

}
}