using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;

namespace TruelyInteractive.ArrayQueuesAndHeaps;

/// <summary>
/// Full API test of the queue, stack, priority and sorted insert methods of Array and Array&lt;T&gt;. Same tests as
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
        TestBothEnds();
        TestPeek();
        TestStack();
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

    private void TestBothEnds()
    {
        var line = new Array { 2 };
        line.AddBack(value: 3);
        line.Push(value: 4);
        line.Enqueue(value: 5);
        line.AddFront(value: 1);
        Expect(line.RecursiveEqual(new Array { 1, 2, 3, 4, 5 }), "untyped: AddBack, Push and Enqueue add at the end, AddFront at the front");
        ExpectEqual(line.RemoveFront().AsInt32(), 1, "untyped: RemoveFront gives the first one");
        ExpectEqual(line.Dequeue().AsInt32(), 2, "untyped: Dequeue gives the first one as well");
        ExpectEqual(line.RemoveBack().AsInt32(), 5, "untyped: RemoveBack gives the last one");
        ExpectEqual(line.Pop().AsInt32(), 4, "untyped: Pop gives the last one as well");
        Expect(line.RecursiveEqual(new Array { 3 }), "untyped: both ends are taken away");

        var typed = new Array<int> { 2 };
        typed.AddBack(value: 3);
        typed.Push(value: 4);
        typed.Enqueue(value: 5);
        typed.AddFront(value: 1);
        Expect(typed.RecursiveEqual(new Array<int> { 1, 2, 3, 4, 5 }), "typed: AddBack, Push and Enqueue add at the end, AddFront at the front");
        ExpectEqual(typed.RemoveFront(), 1, "typed: RemoveFront gives the first one");
        ExpectEqual(typed.Dequeue(), 2, "typed: Dequeue gives the first one as well");
        ExpectEqual(typed.RemoveBack(), 5, "typed: RemoveBack gives the last one");
        ExpectEqual(typed.Pop(), 4, "typed: Pop gives the last one as well");
        Expect(typed.RecursiveEqual(new Array<int> { 3 }), "typed: both ends are taken away");
    }

    private void TestPeek()
    {
        var line = new Array { 1, 2, 3 };
        var typed = new Array<int> { 1, 2, 3 };
        ExpectEqual(line.PeekFront().AsInt32(), 1, "untyped: PeekFront gives the first one");
        ExpectEqual(line.PeekBack().AsInt32(), 3, "untyped: PeekBack gives the last one");
        ExpectEqual(typed.PeekFront(), 1, "typed: PeekFront gives the first one");
        ExpectEqual(typed.PeekBack(), 3, "typed: PeekBack gives the last one");
        Expect(line.RecursiveEqual(new Array { 1, 2, 3 }), "untyped: PeekFront and PeekBack remove nothing");
        Expect(typed.RecursiveEqual(new Array<int> { 1, 2, 3 }), "typed: PeekFront and PeekBack remove nothing");
    }

    // The stack of the wiki guide, section "Other names for both ends".
    private void TestStack()
    {
        var undo = new Array<string>();
        undo.Push(value: "walk");
        undo.Push(value: "attack");
        ExpectEqual(undo.Pop(), "attack", "stack: the last one in is the first one out");
        ExpectEqual(undo.PeekBack(), "walk", "stack: PeekBack shows the next one");
    }

    private void TestHeap()
    {
        var heap = new Array();
        var typed = new Array<int>();
        foreach (int number in new[] { 5, 1, 4, 1, 3 })
        {
            heap.EnqueueByPriority(value: number);
            typed.EnqueueByPriority(value: number);
        }
        ExpectEqual(heap.PeekByPriority().AsInt32(), 1, "untyped: PeekByPriority gives the smallest");
        ExpectEqual(typed.PeekByPriority(), 1, "typed: PeekByPriority gives the smallest");
        ExpectEqual(heap.Count, 5, "PeekByPriority removes nothing");
        var fromHeap = new Array<int>();
        var fromTyped = new Array<int>();
        while (heap.Count > 0)
        {
            fromHeap.Add(heap.DequeueByPriority().AsInt32());
            fromTyped.Add(typed.DequeueByPriority());
        }
        var sorted = new Array<int> { 1, 1, 3, 4, 5 };
        Expect(fromHeap.RecursiveEqual(sorted), "untyped: DequeueByPriority gives the smallest first");
        Expect(fromTyped.RecursiveEqual(sorted), "typed: DequeueByPriority gives the smallest first");
    }

    private void TestHeapWithNumberInFront()
    {
        var orc = new RefCounted();
        var goblin = new RefCounted();
        var turns = new Array<Array>();
        turns.EnqueueByPriority(value: new Array { 15, orc });
        turns.EnqueueByPriority(value: new Array { 12, goblin });
        turns.EnqueueByPriority(value: new Array { 15, goblin });
        Expect(turns.DequeueByPriority().RecursiveEqual(new Array { 12, goblin }), "[12, unit] comes before [15, unit]");
        ExpectEqual(turns.DequeueByPriority()[0].AsInt32(), 15, "equal numbers both come out");
        ExpectEqual(turns.DequeueByPriority()[0].AsInt32(), 15, "equal numbers both come out");
    }

    private void TestHeapCustom()
    {
        var larger = Callable.From(func: (int a, int b) => a > b);
        var heap = new Array();
        var typed = new Array<int>();
        foreach (int number in new[] { 3, 7, 5 })
        {
            heap.EnqueueByPriorityCustom(value: number, func: larger);
            typed.EnqueueByPriorityCustom(value: number, func: larger);
        }
        ExpectEqual(heap.DequeueByPriorityCustom(func: larger).AsInt32(), 7, "untyped: the largest first");
        ExpectEqual(typed.DequeueByPriorityCustom(func: larger), 7, "typed: the largest first");
        ExpectEqual(heap.DequeueByPriorityCustom(func: larger).AsInt32(), 5, "untyped: then the next one");
        ExpectEqual(typed.DequeueByPriorityCustom(func: larger), 5, "typed: then the next one");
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
        numbers.EnqueueByPriority(value: 2);
        ExpectEqual(numbers.DequeueByPriority(), 1, "a sorted array works as a heap");
    }

    private void TestEmpty()
    {
        var larger = Callable.From(func: (int a, int b) => a > b);
        var untyped = new Array();
        ExpectNull(untyped.Dequeue(), "untyped: Dequeue on empty gives null");
        ExpectNull(untyped.DequeueByPriority(), "untyped: DequeueByPriority on empty gives null");
        ExpectNull(untyped.DequeueByPriorityCustom(func: larger), "untyped: DequeueByPriorityCustom on empty gives null");
        ExpectNull(untyped.PeekByPriority(), "untyped: PeekByPriority on empty gives null");
        ExpectNull(untyped.RemoveFront(), "untyped: RemoveFront on empty gives null");
        ExpectNull(untyped.RemoveBack(), "untyped: RemoveBack on empty gives null");
        ExpectNull(untyped.Pop(), "untyped: Pop on empty gives null");
        ExpectNull(untyped.PeekFront(), "untyped: PeekFront on empty gives null");
        ExpectNull(untyped.PeekBack(), "untyped: PeekBack on empty gives null");

        var numbers = new Array<int>();
        ExpectEqual(numbers.Dequeue(), 0, "Array<int>: Dequeue on empty gives 0");
        ExpectEqual(numbers.RemoveFront(), 0, "Array<int>: RemoveFront on empty gives 0");
        ExpectEqual(numbers.RemoveBack(), 0, "Array<int>: RemoveBack on empty gives 0");
        ExpectEqual(numbers.Pop(), 0, "Array<int>: Pop on empty gives 0");
        ExpectEqual(numbers.PeekFront(), 0, "Array<int>: PeekFront on empty gives 0");
        ExpectEqual(numbers.PeekBack(), 0, "Array<int>: PeekBack on empty gives 0");
        ExpectEqual(numbers.DequeueByPriority(), 0, "Array<int>: DequeueByPriority on empty gives 0");
        ExpectEqual(numbers.DequeueByPriorityCustom(func: larger), 0, "Array<int>: DequeueByPriorityCustom on empty gives 0");
        ExpectEqual(numbers.PeekByPriority(), 0, "Array<int>: PeekByPriority on empty gives 0");

        var names = new Array<string>();
        Expect(names.Dequeue() == null, "Array<string>: Dequeue on empty gives null");
        Expect(names.RemoveFront() == null, "Array<string>: RemoveFront on empty gives null");
        Expect(names.RemoveBack() == null, "Array<string>: RemoveBack on empty gives null");
        Expect(names.Pop() == null, "Array<string>: Pop on empty gives null");
        Expect(names.PeekFront() == null, "Array<string>: PeekFront on empty gives null");
        Expect(names.PeekBack() == null, "Array<string>: PeekBack on empty gives null");
        Expect(names.DequeueByPriority() == null, "Array<string>: DequeueByPriority on empty gives null");
        Expect(names.DequeueByPriorityCustom(func: larger) == null, "Array<string>: DequeueByPriorityCustom on empty gives null");
        Expect(names.PeekByPriority() == null, "Array<string>: PeekByPriority on empty gives null");

        var turns = new Array<Array>();
        Expect(turns.DequeueByPriority() == null, "Array<Array>: DequeueByPriority on empty gives null");
    }

    private void TestReadOnly()
    {
        var larger = Callable.From(func: (int a, int b) => a > b);
        var array = new Array { 1, 2, 3 };
        array.MakeReadOnly();
        ExpectReadOnly(() => array.Enqueue(value: 4), "untyped, read-only: Enqueue throws");
        ExpectReadOnly(() => array.Dequeue(), "untyped, read-only: Dequeue throws");
        ExpectReadOnly(() => array.AddBack(value: 4), "untyped, read-only: AddBack throws");
        ExpectReadOnly(() => array.AddFront(value: 0), "untyped, read-only: AddFront throws");
        ExpectReadOnly(() => array.Push(value: 4), "untyped, read-only: Push throws");
        ExpectReadOnly(() => array.RemoveFront(), "untyped, read-only: RemoveFront throws");
        ExpectReadOnly(() => array.RemoveBack(), "untyped, read-only: RemoveBack throws");
        ExpectReadOnly(() => array.Pop(), "untyped, read-only: Pop throws");
        ExpectReadOnly(() => array.EnqueueByPriority(value: 0), "untyped, read-only: EnqueueByPriority throws");
        ExpectReadOnly(() => array.EnqueueByPriorityCustom(value: 9, func: larger), "untyped, read-only: EnqueueByPriorityCustom throws");
        ExpectReadOnly(() => array.DequeueByPriority(), "untyped, read-only: DequeueByPriority throws");
        ExpectReadOnly(() => array.DequeueByPriorityCustom(func: larger), "untyped, read-only: DequeueByPriorityCustom throws");
        ExpectReadOnly(() => array.InsertSorted(value: 2), "untyped, read-only: InsertSorted throws");
        ExpectReadOnly(() => array.InsertSortedCustom(value: 2, func: larger), "untyped, read-only: InsertSortedCustom throws");
        ExpectEqual(array.PeekByPriority().AsInt32(), 1, "untyped, read-only: PeekByPriority works");
        ExpectEqual(array.PeekFront().AsInt32(), 1, "untyped, read-only: PeekFront works");
        ExpectEqual(array.PeekBack().AsInt32(), 3, "untyped, read-only: PeekBack works");
        Expect(array.RecursiveEqual(new Array { 1, 2, 3 }), "untyped, read-only: the array stays as it is");

        var typed = new Array<int> { 1, 2, 3 };
        typed.MakeReadOnly();
        ExpectReadOnly(() => typed.Enqueue(value: 4), "typed, read-only: Enqueue throws");
        ExpectReadOnly(() => typed.Dequeue(), "typed, read-only: Dequeue throws");
        ExpectReadOnly(() => typed.AddBack(value: 4), "typed, read-only: AddBack throws");
        ExpectReadOnly(() => typed.AddFront(value: 0), "typed, read-only: AddFront throws");
        ExpectReadOnly(() => typed.Push(value: 4), "typed, read-only: Push throws");
        ExpectReadOnly(() => typed.RemoveFront(), "typed, read-only: RemoveFront throws");
        ExpectReadOnly(() => typed.RemoveBack(), "typed, read-only: RemoveBack throws");
        ExpectReadOnly(() => typed.Pop(), "typed, read-only: Pop throws");
        ExpectReadOnly(() => typed.EnqueueByPriority(value: 0), "typed, read-only: EnqueueByPriority throws");
        ExpectReadOnly(() => typed.EnqueueByPriorityCustom(value: 9, func: larger), "typed, read-only: EnqueueByPriorityCustom throws");
        ExpectReadOnly(() => typed.DequeueByPriority(), "typed, read-only: DequeueByPriority throws");
        ExpectReadOnly(() => typed.DequeueByPriorityCustom(func: larger), "typed, read-only: DequeueByPriorityCustom throws");
        ExpectReadOnly(() => typed.InsertSorted(value: 2), "typed, read-only: InsertSorted throws");
        ExpectReadOnly(() => typed.InsertSortedCustom(value: 2, func: larger), "typed, read-only: InsertSortedCustom throws");
        ExpectEqual(typed.PeekByPriority(), 1, "typed, read-only: PeekByPriority works");
        ExpectEqual(typed.PeekFront(), 1, "typed, read-only: PeekFront works");
        ExpectEqual(typed.PeekBack(), 3, "typed, read-only: PeekBack works");
        Expect(typed.RecursiveEqual(new Array<int> { 1, 2, 3 }), "typed, read-only: the array stays as it is");

        var empty = new Array<int>();
        empty.MakeReadOnly();
        ExpectReadOnly(() => empty.Dequeue(), "typed, read-only and empty: Dequeue throws");
        ExpectReadOnly(() => empty.RemoveFront(), "typed, read-only and empty: RemoveFront throws");
        ExpectReadOnly(() => empty.RemoveBack(), "typed, read-only and empty: RemoveBack throws");
        ExpectReadOnly(() => empty.Pop(), "typed, read-only and empty: Pop throws");
        ExpectReadOnly(() => empty.DequeueByPriority(), "typed, read-only and empty: DequeueByPriority throws");
        ExpectReadOnly(() => empty.DequeueByPriorityCustom(func: larger), "typed, read-only and empty: DequeueByPriorityCustom throws");
    }

    private void TestWrongType()
    {
        var larger = Callable.From(func: (int a, int b) => a > b);
        var numbers = new Array<int> { 1, 2, 3 };
        // The same array without its type in C#, so that the check happens while the game runs.
        var wrong = (Array)numbers;
        Quietly(() => wrong.Enqueue(value: "Orc"));
        Quietly(() => wrong.AddBack(value: "Orc"));
        Quietly(() => wrong.AddFront(value: "Orc"));
        Quietly(() => wrong.Push(value: "Orc"));
        Quietly(() => wrong.EnqueueByPriority(value: "Orc"));
        Quietly(() => wrong.EnqueueByPriorityCustom(value: "Orc", func: larger));
        ExpectEqual(Quietly(() => wrong.InsertSorted(value: "Orc")), -1, "wrong type: InsertSorted gives -1");
        ExpectEqual(Quietly(() => wrong.InsertSortedCustom(value: "Orc", func: larger)), -1, "wrong type: InsertSortedCustom gives -1");
        Expect(numbers.RecursiveEqual(new Array<int> { 1, 2, 3 }), "wrong type: the array stays as it is");
    }

    private void TestCannotCompare()
    {
        var units = new Array<RefCounted>();
        units.EnqueueByPriority(value: new RefCounted());
        ExpectEqual(units.Count, 1, "the first unit is always added");
        Quietly(() => units.EnqueueByPriority(value: new RefCounted()));
        ExpectEqual(units.Count, 1, "the second unit without a number is not added");
        ExpectEqual(Quietly(() => units.InsertSorted(value: new RefCounted())), -1, "InsertSorted of a unit gives -1");
        var others = new Array { new RefCounted(), new RefCounted(), new RefCounted() };
        int taken = 0;
        while (others.Count > 0 && taken < 4)
        {
            Quietly(() => others.DequeueByPriority());
            taken++;
        }
        ExpectEqual(taken, 3, "a loop over units without a number ends");
    }

    private void TestNoHeap()
    {
        var numbers = new Array { 5, 1, 3 };
        ExpectEqual(Quietly(() => numbers.DequeueByPriority()).AsInt32(), 5, "no heap: DequeueByPriority gives the first element");
        ExpectEqual(numbers.Count, 2, "no heap: DequeueByPriority removes it");
    }

    private void TestWrongFunction()
    {
        var noBool = Callable.From(func: (int a, int b) => 1);
        foreach (Callable function in new[] { noBool, default(Callable) })
        {
            var array = new Array { 1, 2, 3 };
            Quietly(() => array.EnqueueByPriorityCustom(value: 0, func: function));
            ExpectEqual(Quietly(() => array.InsertSortedCustom(value: 0, func: function)), -1, "wrong function: InsertSortedCustom gives -1");
            Expect(array.RecursiveEqual(new Array { 1, 2, 3 }), "wrong function: nothing is added");
            ExpectEqual(Quietly(() => array.DequeueByPriorityCustom(func: function)).AsInt32(), 1, "wrong function: DequeueByPriorityCustom gives the first element");
            ExpectEqual(array.Count, 2, "wrong function: DequeueByPriorityCustom removes it");

            var typed = new Array<int> { 1, 2, 3 };
            Quietly(() => typed.EnqueueByPriorityCustom(value: 0, func: function));
            ExpectEqual(Quietly(() => typed.InsertSortedCustom(value: 0, func: function)), -1, "typed, wrong function: InsertSortedCustom gives -1");
            Expect(typed.RecursiveEqual(new Array<int> { 1, 2, 3 }), "typed, wrong function: nothing is added");
            ExpectEqual(Quietly(() => typed.DequeueByPriorityCustom(func: function)), 1, "typed, wrong function: DequeueByPriorityCustom gives the first element");
            ExpectEqual(typed.Count, 2, "typed, wrong function: DequeueByPriorityCustom removes it");
        }

        // With nothing to compare: a function that cannot be called is an error all the same.
        foreach (Callable function in new[] { default(Callable), new Callable(this, "MissingMethod") })
        {
            var empty = new Array();
            Quietly(() => empty.EnqueueByPriorityCustom(value: 7, func: function));
            ExpectEqual(empty.Count, 0, "no function, empty array: EnqueueByPriorityCustom adds nothing");
            ExpectEqual(Quietly(() => empty.InsertSortedCustom(value: 7, func: function)), -1, "no function, empty array: InsertSortedCustom gives -1");
            ExpectEqual(empty.Count, 0, "no function, empty array: InsertSortedCustom adds nothing");
            var single = new Array<int> { 7 };
            ExpectEqual(Quietly(() => single.DequeueByPriorityCustom(func: function)), 7, "no function, one element: DequeueByPriorityCustom gives it");
            ExpectEqual(single.Count, 0, "no function, one element: DequeueByPriorityCustom removes it");
            ExpectEqual(Quietly(() => single.DequeueByPriorityCustom(func: function)), 0, "no function, typed empty array: DequeueByPriorityCustom gives the default");
            ExpectEqual(single.Count, 0, "no function, typed empty array: DequeueByPriorityCustom leaves it empty");
        }
    }

    // Callable.is_valid() is false for a static method of a script object, but it can be called.
    // Not quiet: an error in the console is a failure here.
    private void TestStaticFunctionOfScript()
    {
        var smaller = new Callable(GetScript().As<Script>(), nameof(Smaller));
        var array = new Array();
        array.EnqueueByPriorityCustom(value: 3, func: smaller);
        ExpectEqual(array.Count, 1, "static function of a script, empty array: EnqueueByPriorityCustom adds the value");
        array.EnqueueByPriorityCustom(value: 1, func: smaller);
        array.EnqueueByPriorityCustom(value: 2, func: smaller);
        Expect(array.RecursiveEqual(new Array { 1, 3, 2 }), "static function of a script: EnqueueByPriorityCustom keeps the smallest in front");
        ExpectEqual(array.DequeueByPriorityCustom(func: smaller).AsInt32(), 1, "static function of a script: DequeueByPriorityCustom gives the smallest");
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
        _locked.EnqueueByPriorityCustom(value: 2, func: smallerAndPush);
        ExpectRefused("EnqueueByPriorityCustom");
        Expect(_locked.RecursiveEqual(new Array { 1, 3, 2 }), "the function cannot add while EnqueueByPriorityCustom compares");
        _refused = 0;
        ExpectEqual(_locked.DequeueByPriorityCustom(func: smallerAndPush).AsInt32(), 1, "DequeueByPriorityCustom gives the smallest");
        ExpectRefused("DequeueByPriorityCustom");
        Expect(_locked.RecursiveEqual(new Array { 2, 3 }), "the function cannot add while DequeueByPriorityCustom compares");
        _refused = 0;
        ExpectEqual(_locked.InsertSortedCustom(value: 4, func: smallerAndPush), 2, "InsertSortedCustom gives the place");
        ExpectRefused("InsertSortedCustom");
        Expect(_locked.RecursiveEqual(new Array { 2, 3, 4 }), "the function cannot add while InsertSortedCustom compares");
        Expect(!_locked.IsReadOnly, "the array can be changed again afterwards");

        _locked = new Array();
        _lockedTyped = new Array<int> { 1, 3 };
        _refused = 0;
        _lockedTyped.EnqueueByPriorityCustom(value: 2, func: smallerAndPush);
        ExpectRefused("typed: EnqueueByPriorityCustom");
        Expect(_lockedTyped.RecursiveEqual(new Array<int> { 1, 3, 2 }), "typed: the function cannot add while EnqueueByPriorityCustom compares");
        _refused = 0;
        ExpectEqual(_lockedTyped.DequeueByPriorityCustom(func: smallerAndPush), 1, "typed: DequeueByPriorityCustom gives the smallest");
        ExpectRefused("typed: DequeueByPriorityCustom");
        Expect(_lockedTyped.RecursiveEqual(new Array<int> { 2, 3 }), "typed: the function cannot add while DequeueByPriorityCustom compares");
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
        array.EnqueueByPriorityCustom(value: 2, func: smallerAndLock);
        Expect(array.RecursiveEqual(new Array { 1, 3, 2 }), "the function cannot lock while EnqueueByPriorityCustom compares");
        ExpectEqual(array.DequeueByPriorityCustom(func: smallerAndLock).AsInt32(), 1, "DequeueByPriorityCustom gives the smallest although the function tries to lock");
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
