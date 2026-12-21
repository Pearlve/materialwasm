namespace Sample;

/// <summary>The tiny program the compiler reads: ints, calls, if, loops, objects, strings, arrays and switch.</summary>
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

    // A switch: one block per case, chosen with a br_table.
    public static int Pick(int n)
    {
        switch (n)
        {
            case 0: return 10;
            case 1: return 20;
            case 2: return 30;
            default: return -1;
        }
    }

    // An object with a field, a constructor and a method.
    public static int Counted(int n)
    {
        var counter = new Counter();
        counter.Add(n);
        counter.Add(n);
        return counter.Value;
    }

    // An int array: newarr, stelem.i4, ldlen and ldelem.i4.
    public static int ArraySum(int n)
    {
        var values = new int[n];
        for (var i = 0; i < n; i++) values[i] = i + 1;

        var total = 0;
        for (var i = 0; i < values.Length; i++) total += values[i];
        return total;
    }

    // Strings: ldstr, String.Concat and String.Length.
    public static int JoinedLength()
    {
        var a = "hello";
        var b = " world";
        return (a + b).Length;
    }

    // String.get_Chars.
    public static int TextChar(int index)
    {
        var text = "abc";
        return text[index];
    }

    // Constructor arguments, and a virtual call that picks the override by the
    // type of the object.
    public static int Areas()
    {
        Shape a = new Square(3);
        Shape b = new Rect(2, 5);
        return a.Area() + b.Area();
    }

    // A static field, held in a wasm global.
    public static int Tallied(int a, int b)
    {
        Tally.Reset();
        Tally.Bump(a);
        Tally.Bump(b);
        return Tally.Value;
    }

    // A string that leaves the module, for the test to read from the heap.
    public static string Greeting()
    {
        var a = "hi ";
        var b = "there";
        return a + b;
    }
}

/// <summary>A virtual method that two subclasses override.</summary>
public class Shape
{
    public virtual int Area() => 0;
}

public sealed class Square : Shape
{
    private readonly int _side;

    public Square(int side)
    {
        _side = side;
    }

    public override int Area() => _side * _side;
}

public sealed class Rect : Shape
{
    private readonly int _width;
    private readonly int _height;

    public Rect(int width, int height)
    {
        _width = width;
        _height = height;
    }

    public override int Area() => _width * _height;
}

/// <summary>A static field. It starts at zero.</summary>
public static class Tally
{
    private static int _count;

    public static void Reset()
    {
        _count = 0;
    }

    public static int Bump(int n)
    {
        _count = _count + n;
        return _count;
    }

    public static int Value => _count;
}

/// <summary>One field, set by the constructor.</summary>
public sealed class Counter
{
    private int _value;

    public Counter()
    {
        _value = 1;
    }

    public int Add(int n)
    {
        _value = _value + n;
        return _value;
    }

    public int Value => _value;
}
