using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;

namespace TruelyInteractive.ArrayQueuesAndHeaps;

/// <summary>
/// Full API test of the queue, heap and sorted insert methods of Array and Array&lt;T&gt;. Same tests as
/// scripts/gd/Test.gd. A read-only array throws here, and an empty Array&lt;T&gt; gives the default of T.
/// </summary>
public partial class Test : FeatureTest
{
    private Array _locked = new();
    private Array<int> _lockedTyped = new();
    private int _refused;

    protected override Task RunTests()
    {
        TestQueue();
        TestHeap();
        TestHeapWithNumberInFront();
        TestHeapCustom();
        TestInsertSorted();
        TestSortedArrayIsHeap();
        TestEmpty();
        TestReadOnly();
        TestWrongType();
        TestCannotCompare();
        TestNoHeap();
        TestWrongFunction();
        TestStaticFunctionOfScript();
        TestFunctionChangesArray();
        TestFunctionLocksArray();
        return Task.CompletedTask;
    }

    private void TestQueue()
    {
        var line = new Array();
        line.Enqueue(value: "Goblin");
        line.Enqueue(value: "Orc");
        ExpectEqual(line.Dequeue().AsString(), "Goblin", "untyped: Dequeue gives the first one");
        line.Enqueue(value: "Troll");
        Expect(line.RecursiveEqual(new Array { "Orc", "Troll" }), "untyped: the others keep their order");

        var typed = new Array<string>();
        typed.Enqueue(value: "Goblin");
        typed.Enqueue(value: "Orc");
        ExpectEqual(typed.Dequeue(), "Goblin", "typed: Dequeue gives the first one");
        ExpectEqual(typed.Count, 1, "typed: Dequeue removes it");
    }

    private void TestHeap()
    {
        var heap = new Array();
        var typed = new Array<int>();
        foreach (int number in new[] { 5, 1, 4, 1, 3 })
        {
            heap.HeapPush(value: number);
            typed.HeapPush(value: number);
        }
        ExpectEqual(heap.HeapPeek().AsInt32(), 1, "untyped: HeapPeek gives the smallest");
        ExpectEqual(typed.HeapPeek(), 1, "typed: HeapPeek gives the smallest");
        ExpectEqual(heap.Count, 5, "HeapPeek removes nothing");
        var fromHeap = new Array<int>();
        var fromTyped = new Array<int>();
        while (heap.Count > 0)
        {
            fromHeap.Add(heap.HeapPop().AsInt32());
            fromTyped.Add(typed.HeapPop());
        }
        var sorted = new Array<int> { 1, 1, 3, 4, 5 };
        Expect(fromHeap.RecursiveEqual(sorted), "untyped: HeapPop gives the smallest first");
        Expect(fromTyped.RecursiveEqual(sorted), "typed: HeapPop gives the smallest first");
    }

    private void TestHeapWithNumberInFront()
    {
        var orc = new RefCounted();
        var goblin = new RefCounted();
        var turns = new Array<Array>();
        turns.HeapPush(value: new Array { 15, orc });
        turns.HeapPush(value: new Array { 12, goblin });
        turns.HeapPush(value: new Array { 15, goblin });
        Expect(turns.HeapPop().RecursiveEqual(new Array { 12, goblin }), "[12, unit] comes before [15, unit]");
        ExpectEqual(turns.HeapPop()[0].AsInt32(), 15, "equal numbers both come out");
        ExpectEqual(turns.HeapPop()[0].AsInt32(), 15, "equal numbers both come out");
    }

    private void TestHeapCustom()
    {
        var larger = Callable.From(func: (int a, int b) => a > b);
        var heap = new Array();
        var typed = new Array<int>();
        foreach (int number in new[] { 3, 7, 5 })
        {
            heap.HeapPushCustom(value: number, func: larger);
            typed.HeapPushCustom(value: number, func: larger);
        }
        ExpectEqual(heap.HeapPopCustom(func: larger).AsInt32(), 7, "untyped: the largest first");
        ExpectEqual(typed.HeapPopCustom(func: larger), 7, "typed: the largest first");
        ExpectEqual(heap.HeapPopCustom(func: larger).AsInt32(), 5, "untyped: then the next one");
        ExpectEqual(typed.HeapPopCustom(func: larger), 5, "typed: then the next one");
    }

    private void TestInsertSorted()
    {
        var scores = new Array<int> { 100, 250, 400 };
        ExpectEqual(scores.InsertSorted(value: 300), 2, "typed: InsertSorted returns the place");
        Expect(scores.RecursiveEqual(new Array<int> { 100, 250, 300, 400 }), "typed: the array stays sorted");
        var untyped = new Array { 100, 250, 250 };
        ExpectEqual(untyped.InsertSorted(value: 250), 3, "untyped: an equal value goes behind the others");

        var better = Callable.From(func: (int a, int b) => a > b);
        var best = new Array<int> { 400, 250 };
        ExpectEqual(best.InsertSortedCustom(value: 300, func: better), 1, "typed: InsertSortedCustom uses the function");
        var bestUntyped = new Array { 400, 250 };
        ExpectEqual(bestUntyped.InsertSortedCustom(value: 250, func: better), 2, "untyped: an equal score goes behind the others");
    }

    private void TestSortedArrayIsHeap()
    {
        var numbers = new Array<int> { 5, 1, 3 };
        numbers.Sort();
        numbers.HeapPush(value: 2);
        ExpectEqual(numbers.HeapPop(), 1, "a sorted array works as a heap");
    }

    private void TestEmpty()
    {
        var larger = Callable.From(func: (int a, int b) => a > b);
        var untyped = new Array();
        ExpectNull(untyped.Dequeue(), "untyped: Dequeue on empty gives null");
        ExpectNull(untyped.HeapPop(), "untyped: HeapPop on empty gives null");
        ExpectNull(untyped.HeapPopCustom(func: larger), "untyped: HeapPopCustom on empty gives null");
        ExpectNull(untyped.HeapPeek(), "untyped: HeapPeek on empty gives null");

        var numbers = new Array<int>();
        ExpectEqual(numbers.Dequeue(), 0, "Array<int>: Dequeue on empty gives 0");
        ExpectEqual(numbers.HeapPop(), 0, "Array<int>: HeapPop on empty gives 0");
        ExpectEqual(numbers.HeapPopCustom(func: larger), 0, "Array<int>: HeapPopCustom on empty gives 0");
        ExpectEqual(numbers.HeapPeek(), 0, "Array<int>: HeapPeek on empty gives 0");

        var names = new Array<string>();
        Expect(names.Dequeue() == null, "Array<string>: Dequeue on empty gives null");
        Expect(names.HeapPop() == null, "Array<string>: HeapPop on empty gives null");
        Expect(names.HeapPopCustom(func: larger) == null, "Array<string>: HeapPopCustom on empty gives null");
        Expect(names.HeapPeek() == null, "Array<string>: HeapPeek on empty gives null");

        var turns = new Array<Array>();
        Expect(turns.HeapPop() == null, "Array<Array>: HeapPop on empty gives null");
    }

    private void TestReadOnly()
    {
        var larger = Callable.From(func: (int a, int b) => a > b);
        var array = new Array { 1, 2, 3 };
        array.MakeReadOnly();
        ExpectReadOnly(() => array.Enqueue(value: 4), "untyped, read-only: Enqueue throws");
        ExpectReadOnly(() => array.Dequeue(), "untyped, read-only: Dequeue throws");
        ExpectReadOnly(() => array.HeapPush(value: 0), "untyped, read-only: HeapPush throws");
        ExpectReadOnly(() => array.HeapPushCustom(value: 9, func: larger), "untyped, read-only: HeapPushCustom throws");
        ExpectReadOnly(() => array.HeapPop(), "untyped, read-only: HeapPop throws");
        ExpectReadOnly(() => array.HeapPopCustom(func: larger), "untyped, read-only: HeapPopCustom throws");
        ExpectReadOnly(() => array.InsertSorted(value: 2), "untyped, read-only: InsertSorted throws");
        ExpectReadOnly(() => array.InsertSortedCustom(value: 2, func: larger), "untyped, read-only: InsertSortedCustom throws");
        ExpectEqual(array.HeapPeek().AsInt32(), 1, "untyped, read-only: HeapPeek works");
        Expect(array.RecursiveEqual(new Array { 1, 2, 3 }), "untyped, read-only: the array stays as it is");

        var typed = new Array<int> { 1, 2, 3 };
        typed.MakeReadOnly();
        ExpectReadOnly(() => typed.Enqueue(value: 4), "typed, read-only: Enqueue throws");
        ExpectReadOnly(() => typed.Dequeue(), "typed, read-only: Dequeue throws");
        ExpectReadOnly(() => typed.HeapPush(value: 0), "typed, read-only: HeapPush throws");
        ExpectReadOnly(() => typed.HeapPushCustom(value: 9, func: larger), "typed, read-only: HeapPushCustom throws");
        ExpectReadOnly(() => typed.HeapPop(), "typed, read-only: HeapPop throws");
        ExpectReadOnly(() => typed.HeapPopCustom(func: larger), "typed, read-only: HeapPopCustom throws");
        ExpectReadOnly(() => typed.InsertSorted(value: 2), "typed, read-only: InsertSorted throws");
        ExpectReadOnly(() => typed.InsertSortedCustom(value: 2, func: larger), "typed, read-only: InsertSortedCustom throws");
        ExpectEqual(typed.HeapPeek(), 1, "typed, read-only: HeapPeek works");
        Expect(typed.RecursiveEqual(new Array<int> { 1, 2, 3 }), "typed, read-only: the array stays as it is");

        var empty = new Array<int>();
        empty.MakeReadOnly();
        ExpectReadOnly(() => empty.Dequeue(), "typed, read-only and empty: Dequeue throws");
        ExpectReadOnly(() => empty.HeapPop(), "typed, read-only and empty: HeapPop throws");
        ExpectReadOnly(() => empty.HeapPopCustom(func: larger), "typed, read-only and empty: HeapPopCustom throws");
    }

    private void TestWrongType()
    {
        var larger = Callable.From(func: (int a, int b) => a > b);
        var numbers = new Array<int> { 1, 2, 3 };
        // The same array without its type in C#, so that the check happens while the game runs.
        var wrong = (Array)numbers;
        Quietly(() => wrong.Enqueue(value: "Orc"));
        Quietly(() => wrong.HeapPush(value: "Orc"));
        Quietly(() => wrong.HeapPushCustom(value: "Orc", func: larger));
        ExpectEqual(Quietly(() => wrong.InsertSorted(value: "Orc")), -1, "wrong type: InsertSorted gives -1");
        ExpectEqual(Quietly(() => wrong.InsertSortedCustom(value: "Orc", func: larger)), -1, "wrong type: InsertSortedCustom gives -1");
        Expect(numbers.RecursiveEqual(new Array<int> { 1, 2, 3 }), "wrong type: the array stays as it is");
    }

    private void TestCannotCompare()
    {
        var units = new Array<RefCounted>();
        units.HeapPush(value: new RefCounted());
        ExpectEqual(units.Count, 1, "the first unit is always added");
        Quietly(() => units.HeapPush(value: new RefCounted()));
        ExpectEqual(units.Count, 1, "the second unit without a number is not added");
        ExpectEqual(Quietly(() => units.InsertSorted(value: new RefCounted())), -1, "InsertSorted of a unit gives -1");
        var others = new Array { new RefCounted(), new RefCounted(), new RefCounted() };
        int taken = 0;
        while (others.Count > 0 && taken < 4)
        {
            Quietly(() => others.HeapPop());
            taken++;
        }
        ExpectEqual(taken, 3, "a loop over units without a number ends");
    }

    private void TestNoHeap()
    {
        var numbers = new Array { 5, 1, 3 };
        ExpectEqual(Quietly(() => numbers.HeapPop()).AsInt32(), 5, "no heap: HeapPop gives the first element");
        ExpectEqual(numbers.Count, 2, "no heap: HeapPop removes it");
    }

    private void TestWrongFunction()
    {
        var noBool = Callable.From(func: (int a, int b) => 1);
        foreach (Callable function in new[] { noBool, default(Callable) })
        {
            var array = new Array { 1, 2, 3 };
            Quietly(() => array.HeapPushCustom(value: 0, func: function));
            ExpectEqual(Quietly(() => array.InsertSortedCustom(value: 0, func: function)), -1, "wrong function: InsertSortedCustom gives -1");
            Expect(array.RecursiveEqual(new Array { 1, 2, 3 }), "wrong function: nothing is added");
            ExpectEqual(Quietly(() => array.HeapPopCustom(func: function)).AsInt32(), 1, "wrong function: HeapPopCustom gives the first element");
            ExpectEqual(array.Count, 2, "wrong function: HeapPopCustom removes it");

            var typed = new Array<int> { 1, 2, 3 };
            Quietly(() => typed.HeapPushCustom(value: 0, func: function));
            ExpectEqual(Quietly(() => typed.InsertSortedCustom(value: 0, func: function)), -1, "typed, wrong function: InsertSortedCustom gives -1");
            Expect(typed.RecursiveEqual(new Array<int> { 1, 2, 3 }), "typed, wrong function: nothing is added");
            ExpectEqual(Quietly(() => typed.HeapPopCustom(func: function)), 1, "typed, wrong function: HeapPopCustom gives the first element");
            ExpectEqual(typed.Count, 2, "typed, wrong function: HeapPopCustom removes it");
        }

        // With nothing to compare: a function that cannot be called is an error all the same.
        foreach (Callable function in new[] { default(Callable), new Callable(this, "MissingMethod") })
        {
            var empty = new Array();
            Quietly(() => empty.HeapPushCustom(value: 7, func: function));
            ExpectEqual(empty.Count, 0, "no function, empty array: HeapPushCustom adds nothing");
            ExpectEqual(Quietly(() => empty.InsertSortedCustom(value: 7, func: function)), -1, "no function, empty array: InsertSortedCustom gives -1");
            ExpectEqual(empty.Count, 0, "no function, empty array: InsertSortedCustom adds nothing");
            var single = new Array<int> { 7 };
            ExpectEqual(Quietly(() => single.HeapPopCustom(func: function)), 7, "no function, one element: HeapPopCustom gives it");
            ExpectEqual(single.Count, 0, "no function, one element: HeapPopCustom removes it");
            ExpectEqual(Quietly(() => single.HeapPopCustom(func: function)), 0, "no function, typed empty array: HeapPopCustom gives the default");
            ExpectEqual(single.Count, 0, "no function, typed empty array: HeapPopCustom leaves it empty");
        }
    }

    // Callable.is_valid() is false for a static method of a script object, but it can be called.
    // Not quiet: an error in the console is a failure here.
    private void TestStaticFunctionOfScript()
    {
        var smaller = new Callable(GetScript().As<Script>(), nameof(Smaller));
        var array = new Array();
        array.HeapPushCustom(value: 3, func: smaller);
        ExpectEqual(array.Count, 1, "static function of a script, empty array: HeapPushCustom adds the value");
        array.HeapPushCustom(value: 1, func: smaller);
        array.HeapPushCustom(value: 2, func: smaller);
        Expect(array.RecursiveEqual(new Array { 1, 3, 2 }), "static function of a script: HeapPushCustom keeps the smallest in front");
        ExpectEqual(array.HeapPopCustom(func: smaller).AsInt32(), 1, "static function of a script: HeapPopCustom gives the smallest");
        ExpectEqual(array.InsertSortedCustom(value: 4, func: smaller), 2, "static function of a script: InsertSortedCustom gives the place");
        Expect(array.RecursiveEqual(new Array { 2, 3, 4 }), "static function of a script: InsertSortedCustom adds the value");
    }

    private static bool Smaller(int a, int b) => a < b;

    private void TestFunctionChangesArray()
    {
        var smallerAndPush = Callable.From(func: (int a, int b) => SmallerAndPush(a, b));

        _locked = new Array { 1, 3 };
        _lockedTyped = new Array<int>();
        _refused = 0;
        _locked.HeapPushCustom(value: 2, func: smallerAndPush);
        ExpectRefused("HeapPushCustom");
        Expect(_locked.RecursiveEqual(new Array { 1, 3, 2 }), "the function cannot add while HeapPushCustom compares");
        _refused = 0;
        ExpectEqual(_locked.HeapPopCustom(func: smallerAndPush).AsInt32(), 1, "HeapPopCustom gives the smallest");
        ExpectRefused("HeapPopCustom");
        Expect(_locked.RecursiveEqual(new Array { 2, 3 }), "the function cannot add while HeapPopCustom compares");
        _refused = 0;
        ExpectEqual(_locked.InsertSortedCustom(value: 4, func: smallerAndPush), 2, "InsertSortedCustom gives the place");
        ExpectRefused("InsertSortedCustom");
        Expect(_locked.RecursiveEqual(new Array { 2, 3, 4 }), "the function cannot add while InsertSortedCustom compares");
        Expect(!_locked.IsReadOnly, "the array can be changed again afterwards");

        _locked = new Array();
        _lockedTyped = new Array<int> { 1, 3 };
        _refused = 0;
        _lockedTyped.HeapPushCustom(value: 2, func: smallerAndPush);
        ExpectRefused("typed: HeapPushCustom");
        Expect(_lockedTyped.RecursiveEqual(new Array<int> { 1, 3, 2 }), "typed: the function cannot add while HeapPushCustom compares");
        _refused = 0;
        ExpectEqual(_lockedTyped.HeapPopCustom(func: smallerAndPush), 1, "typed: HeapPopCustom gives the smallest");
        ExpectRefused("typed: HeapPopCustom");
        Expect(_lockedTyped.RecursiveEqual(new Array<int> { 2, 3 }), "typed: the function cannot add while HeapPopCustom compares");
        _refused = 0;
        ExpectEqual(_lockedTyped.InsertSortedCustom(value: 4, func: smallerAndPush), 2, "typed: InsertSortedCustom gives the place");
        ExpectRefused("typed: InsertSortedCustom");
        Expect(_lockedTyped.RecursiveEqual(new Array<int> { 2, 3, 4 }), "typed: the function cannot add while InsertSortedCustom compares");
        Expect(!_lockedTyped.IsReadOnly, "typed: the array can be changed again afterwards");
    }

    private void TestFunctionLocksArray()
    {
        var array = new Array { 1, 3 };
        var smallerAndLock = Callable.From(func: (int a, int b) =>
        {
            Quietly(() => array.MakeReadOnly());
            return a < b;
        });
        array.HeapPushCustom(value: 2, func: smallerAndLock);
        Expect(array.RecursiveEqual(new Array { 1, 3, 2 }), "the function cannot lock while HeapPushCustom compares");
        ExpectEqual(array.HeapPopCustom(func: smallerAndLock).AsInt32(), 1, "HeapPopCustom gives the smallest although the function tries to lock");
        ExpectEqual(array.InsertSortedCustom(value: 4, func: smallerAndLock), 2, "InsertSortedCustom gives the place although the function tries to lock");
        Expect(!array.IsReadOnly, "the array is not locked afterwards");
    }

    /// <summary>Tries to add to the array that is compared. Only that array is read-only meanwhile.</summary>
    private bool SmallerAndPush(int a, int b)
    {
        Array target = _lockedTyped.Count > 0 ? (Array)_lockedTyped : _locked;
        try
        {
            target.Add(100);
        }
        catch (System.InvalidOperationException)
        {
            // Uncaught, the function would give no bool and nothing would be added.
            _refused++;
        }
        return a < b;
    }

    private void ExpectRefused(string method)
        => Expect(_refused > 0, $"{method}: the function got the read-only exception");

    // For a call that reports an error on purpose. FAIL lines are errors too, so they are on again right after it.
    private static void Quietly(System.Action call) => Quietly(() =>
    {
        call();
        return true;
    });

    private static T Quietly<T>(System.Func<T> call)
    {
        Engine.PrintErrorMessages = false;
        try
        {
            return call();
        }
        finally
        {
            Engine.PrintErrorMessages = true;
        }
    }

    private void ExpectNull(Variant actual, string message)
        => Expect(actual.VariantType == Variant.Type.Nil, $"{message} (got {actual})");

    private void ExpectReadOnly(System.Action action, string message)
    {
        try
        {
            action();
            Expect(false, message);
        }
        catch (System.InvalidOperationException)
        {
            Expect(true, message);
        }
    }
}
