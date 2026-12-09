namespace Sample;

/// <summary>The tiny program the compiler reads. Ints, calls, if and loops.</summary>
public static class Program
{
    public static int Add(int a, int b) => a + b;

    public static int MulAdd(int a, int b, int c) => a * b + c;

    public static int Average(int a, int b) => (a + b) / 2;

    public static int Combo(int a, int b) => Add(a, b) * 2;

    public static int Local(int a)
    {
        var t = a + 1;
        return t * 2;
    }

    public static int Negate(int a) => -a;

    public static bool Greater(int a, int b) => a > b;

    public static int Max(int a, int b)
    {
        if (a > b) return a;
        return b;
    }

    public static int Abs(int a)
    {
        if (a < 0) return -a;
        return a;
    }

    public static int Sum(int n)
    {
        var total = 0;
        var i = 0;
        while (i < n)
        {
            total += i;
            i++;
        }
        return total;
    }

    public static int Factorial(int n)
    {
        var result = 1;
        for (var i = 2; i <= n; i++) result *= i;
        return result;
    }
}
