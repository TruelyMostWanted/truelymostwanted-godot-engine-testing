// The same as Example.gd in C#: ten cars share one tuning, the green car has its own copy.
// Without a window the scene goes through all buttons by itself and ends.
// Same as scripts/gd/Example.gd.
// Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Shared-Vehicle-Tuning
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.SharedVehicleTuning;

public partial class Example : Node3D
{
    private readonly PackedScene _carScene = GD.Load<PackedScene>("res://shared-vehicle-tuning/resources/car.tscn"); // Without data.
    private readonly VehicleData _tuning = GD.Load<VehicleData>("res://shared-vehicle-tuning/resources/tuning.tres"); // Its rear set is rear.tres.
    private readonly List<VehicleBody3D> _cars = new(); // The ten with the same tuning.
    private VehicleBody3D _ownCar;
    private VehicleWheel3D _lostWheel;
    private int _checks;
    private int _failed;

    public override async void _Ready()
    {
        BuildGround();
        for (int i = 0; i < 10; i++)
        {
            VehicleBody3D car = AddCar(car: _carScene.Instantiate<VehicleBody3D>(), place: i);
            car.VehicleData = _tuning;
            _cars.Add(car);
        }
        _ownCar = AddCar(car: _carScene.Instantiate<VehicleBody3D>(), place: 10);
        _ownCar.VehicleData = (VehicleData)_tuning.Duplicate(); // Separates the sets too, also rear.tres.
        _ownCar.GetNode<MeshInstance3D>("Body").MaterialOverride = new StandardMaterial3D { AlbedoColor = Colors.SeaGreen };
        BuildButtons();
        if (DisplayServer.GetName() == "headless")
        {
            await GoThroughAll();
            GD.Print($"== shared-vehicle-tuning, C#: {_checks} checks, {_failed} failed");
            GetTree().Quit(_failed > 0 ? 1 : 0);
        }
    }

    private VehicleBody3D AddCar(VehicleBody3D car, int place)
    {
        car.Position = new Vector3(4.0f * place - 20.0f, 0.6f, 0);
        AddChild(car);
        return car;
    }

    private static void SetStiffness(VehicleData data, float stiffness)
    {
        data.Wheels.SuspensionStiffness = stiffness;
        data.RearWheels.SuspensionStiffness = stiffness;
    }

    private static void Drive(VehicleBody3D car)
    {
        car.Brake = 0;
        car.EngineForce = 1500;
    }

    private static void Stop(VehicleBody3D car)
    {
        car.EngineForce = 0;
        car.Brake = 30;
    }

    // A flat: a set only for this wheel, all else of it stays as in the shared one.
    private void MakeFlat()
    {
        var wheel = _cars[3].GetNode<VehicleWheel3D>("FrontLeft");
        var flat = (VehicleWheelData)wheel.GetUsedWheelData().Duplicate();
        flat.WheelRestLength = 0.02f;
        wheel.WheelData = flat;
    }

    private void RepairFlat() => _cars[3].GetNode<VehicleWheel3D>("FrontLeft").WheelData = null;

    private void LoseWheel()
    {
        if (_lostWheel == null)
        {
            _lostWheel = _cars[4].GetNode<VehicleWheel3D>("FrontLeft");
            _cars[4].RemoveChild(_lostWheel);
        }
    }

    private void AddWheelAgain()
    {
        if (_lostWheel != null)
        {
            _lostWheel.Position = new Vector3(0.8f, 0, 1.3f);
            _cars[4].AddChild(_lostWheel);
            _lostWheel = null;
        }
    }

    private void TakeDataAway() => _cars[5].VehicleData = null;

    private void GiveDataBack() => _cars[5].VehicleData = _tuning;

    // A car with wheels at these places, from the front to the rear. It is not driven here.
    private string Sides(params Vector2[] places)
    {
        var car = new VehicleBody3D { VehicleData = _tuning, Position = new Vector3(0, 50, 0) };
        foreach (Vector2 place in places)
        {
            car.AddChild(new VehicleWheel3D { Position = new Vector3(place.X, 0, place.Y) });
        }
        AddChild(car);
        string result = SetsOf(car);
        car.QueueFree();
        return result;
    }

    private async Task GoThroughAll()
    {
        await Wait(6);
        foreach (VehicleBody3D car in _cars) // In Jolt Physics a car does not fall asleep by itself.
        {
            car.Sleeping = true;
        }
        await Wait(1);
        Check(_cars.Skip(1).All(car => car.Sleeping), "the cars are parked and sleep");
        float[] heights = _cars.Select(car => car.Position.Y).ToArray();
        float ownHeight = _ownCar.Position.Y;

        Drive(_cars[0]);
        await Wait(1);
        SetStiffness(data: _tuning, stiffness: 100);
        float jump = 0;
        for (int i = 0; i < 60; i++)
        {
            float before = _cars[0].Position.Y;
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            jump = Math.Max(jump, Math.Abs(_cars[0].Position.Y - before));
        }
        Check(jump < 0.02f, $"the car that drives changes without a jump, at most {jump:F4} m per step");
        int risen = Enumerable.Range(1, 9).Count(i => _cars[i].Position.Y > heights[i] + 0.02f);
        Check(risen == 9, $"{risen} of 9 parked cars stand higher at once");
        Check(Mathf.IsEqualApprox(_ownCar.Position.Y, ownHeight), "the car with its own copy stays");
        SetStiffness(data: _ownCar.VehicleData, stiffness: 20);
        await Wait(2);
        Check(_ownCar.Position.Y < ownHeight - 0.02f, "its own copy changes it");
        Check(_tuning.Wheels.SuspensionStiffness == 100 && _tuning.RearWheels.SuspensionStiffness == 100, "and not the shared tuning with rear.tres");

        Drive(_cars[2]);
        Stop(_cars[0]);
        await Wait(2);
        Check(_cars[0].LinearVelocity.Length() < 0.1f && _cars[2].LinearVelocity.Length() > 2, "one car brakes, the other one drives on");
        Stop(_cars[2]);

        MakeFlat();
        await Wait(2);
        Check(_cars[3].GlobalBasis.Y.AngleTo(Vector3.Up) > 0.02f, "the car with a flat leans");
        Check(SetsOf(_cars[3]) == "WFRR", "only the wheel with the flat has another set: " + SetsOf(_cars[3]));
        RepairFlat();
        Check(SetsOf(_cars[3]) == "FFRR", "the flat is repaired");

        _tuning.RearWheels = null;
        Check(SetsOf(_cars[5]) == "FFFF", "without a rear set all wheels take the same one");
        _tuning.RearWheels = GD.Load<VehicleWheelData>("res://shared-vehicle-tuning/resources/rear.tres");
        TakeDataAway();
        Check(SetsOf(_cars[5]) == "----", "without data the wheels use their own values");
        await Wait(3);
        Check(_cars[5].Position.Y < _cars[6].Position.Y - 0.02f, "and the car stands lower with them");
        GiveDataBack();
        Check(SetsOf(_cars[5]) == "FFRR", "the data are back");

        LoseWheel();
        Check(SetsOf(_cars[4]) == "FRR", "a lost wheel changes nothing for the others: " + SetsOf(_cars[4]));
        AddWheelAgain();
        Check(SetsOf(_cars[4]) == "FRRF", "the new wheel takes the front set: " + SetsOf(_cars[4]));

        Check(Sides(new(0, 1), new(0.8f, -1), new(-0.8f, -1)) == "FRR", "three wheels");
        Check(Sides(new(1, 3), new(-1, 3), new(1, 0.001f), new(-1, -0.001f), new(1, -3), new(-1, -3)) == "FFRRRR", "six wheels, the middle axle exactly in the middle");
        Check(Sides(new(1, 0), new(-1, 0), new(1, -3), new(-1, -3)) == "FFRR", "the origin at the front axle");

        var copy = new PackedScene();
        var unchanged = _carScene.Instantiate<VehicleBody3D>();
        VehicleData created = unchanged.CreateVehicleData();
        Check(created.Wheels.SuspensionStiffness == 25 && created.RearWheels == null, "CreateVehicleData() takes the values of the wheels");
        copy.Pack(unchanged);
        unchanged.Free();
        DirAccess.MakeDirRecursiveAbsolute("user://shared-vehicle-tuning");
        ResourceSaver.Save(copy, "user://shared-vehicle-tuning/cs_car.tscn");
        string text = FileAccess.GetFileAsString("user://shared-vehicle-tuning/cs_car.tscn");
        Check(text.Contains("suspension_stiffness = 25.0") && !text.Contains("wheel_data") && !text.Contains("wheel_axle") && !text.Contains("vehicle_data"), "a car from before is saved without a new line");
    }

    // One letter per wheel: W its own set, F for all wheels, R the rear set, - its own values.
    private static string SetsOf(VehicleBody3D car)
    {
        string result = "";
        foreach (VehicleWheel3D wheel in car.GetChildren().OfType<VehicleWheel3D>())
        {
            VehicleWheelData used = wheel.GetUsedWheelData();
            result += used == null ? "-" : used == wheel.WheelData ? "W" : used == car.VehicleData.RearWheels ? "R" : "F";
        }
        return result;
    }

    private async Task Wait(float seconds)
    {
        for (int i = 0; i < (int)(seconds * Engine.PhysicsTicksPerSecond); i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }

    private void Check(bool good, string what)
    {
        _checks++;
        _failed += good ? 0 : 1;
        GD.Print(good ? "PASS " : "FAIL ", what);
    }

    private void BuildButtons()
    {
        var column = new VBoxContainer { Position = new Vector2(24, 24) };
        AddChild(column);
        foreach ((string text, Action action) in new (string, Action)[]
        {
            ("All ten cars: hard springs", () => SetStiffness(data: _tuning, stiffness: 100)),
            ("All ten cars: soft springs", () => SetStiffness(data: _tuning, stiffness: 20)),
            ("Green car: hard springs", () => SetStiffness(data: _ownCar.VehicleData, stiffness: 100)),
            ("Green car: soft springs", () => SetStiffness(data: _ownCar.VehicleData, stiffness: 20)),
            ("Car 1: drive", () => Drive(_cars[0])),
            ("Car 1: brake", () => Stop(_cars[0])),
            ("Car 4: a flat", MakeFlat),
            ("Car 4: repair it", RepairFlat),
            ("Car 5: lose a wheel", LoseWheel),
            ("Car 5: put it on again", AddWheelAgain),
            ("Car 6: take the data away", TakeDataAway),
            ("Car 6: give them back", GiveDataBack),
        })
        {
            var button = new Button { Text = text, Alignment = HorizontalAlignment.Left };
            button.Pressed += action;
            column.AddChild(button);
        }
    }

    private void BuildGround()
    {
        var ground = new StaticBody3D();
        ground.AddChild(new CollisionShape3D { Shape = new WorldBoundaryShape3D() });
        ground.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(400, 400) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Colors.DimGray },
        });
        AddChild(ground);
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 30, 0) });
        var camera = new Camera3D();
        AddChild(camera);
        camera.LookAtFromPosition(new Vector3(0, 9, 24), Vector3.Zero);
    }
}
