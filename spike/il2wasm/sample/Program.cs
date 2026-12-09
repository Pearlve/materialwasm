namespace Sample;

/// <summary>The tiny program the compiler reads. Only ints, no branches yet.</summary>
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
}
