using System;
using System.Collections.Generic;
using Backrooms.Scripts.Components;
using Godot;

namespace Backrooms.Scripts.Enemy;

public partial class Enemy : CharacterBody3D
{
	[ExportGroup("Movement")] [Export] public float Speed = 3.0f;
	private float _gravity = ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle();
	[ExportGroup("References")] [Export] public CharacterBody3D Player;

	[ExportGroup("Components")] [Export] public Vision Vision;

	[ExportGroup("Sounds")] [Export] public AudioStreamPlayer3D Steps;
	[Export] public AudioStreamPlayer3D Scream;
	private double StepTime = 0;

	// In seconds
	private const double StepDuration = 0.8;
	private const double ScreamCooldown = 5;

	// How close to its destination a wandering enemy picks another one, in meters
	private const float ReachedDistance = 3f;

	// How long a wandering enemy pushes against a wall before it picks another destination, in seconds
	private const double MaxStuckTime = 0.5;
	private double _stuckTime;

	[ExportGroup("Navigation")] [Export] public NavigationAgent3D PlayerNavigationAgent3D;
	[Export] public NavigationAgent3D PathNavigationAgent3D;

	[ExportGroup("Animations")] [Export] public AnimationTree AnimationTree;

	private Vector3 _newGlobalPosition;
	private double _timeElapsed;
	private bool _isHunting;
	private double _timeFromLastScream = 0;
	private BackroomsGenerator Generator;
	private Vector3 CurrentLocation = new(0, 0, 0);

	public override void _Ready()
	{
		_timeElapsed = 0;
		Player = GetParent().GetNode<CharacterBody3D>("Player");
		Generator = GetParent().GetNode<BackroomsGenerator>("Generator");
	}

	public override void _PhysicsProcess(double delta)
	{
		var velocity = Velocity;
		if (Position.Y > 0.5) Position = new Vector3(Position.X, 0.5f, Position.Z);
		_UpdateAnimations(delta);

		_isHunting = Vision.Sees(Player);

		if (_isHunting)
		{
			_timeElapsed = 3;
			_UpdateTargetLocation(Player.GlobalPosition);
		}

		_timeFromLastScream -= delta;
		_timeElapsed -= delta;

		_UpdateDirection();

		_Rotate();

		_PlaySounds(delta);

		if (!IsInsideTree())
		{
			TooFar();
			return;
		}

		var previousPosition = GlobalPosition;
		MoveAndSlide();
		var isMoving = GlobalPosition.DistanceTo(previousPosition) > 0.1f * Speed * (float)delta;
		_stuckTime = isMoving ? 0 : _stuckTime + delta;

		TooFar();
		if (Player.GlobalPosition.DistanceTo(GlobalPosition) < 1.5f && _timeElapsed > 0)
		{
			//Console.WriteLine("FUCKING HELL");
			_isHunting = true;
			_on_to_player_navigation_agent_target_reached();
		}
	}

	private void TooFar()
	{
		if (GlobalPosition.DistanceTo(Player.GlobalPosition) > 50)
		{
			GetParent().GetNode<BackroomsGenerator>("Generator").CurrentEnemies--;
			QueueFree();
		}
	}

	private void _UpdateAnimations(double delta)
	{
		AnimationTree.Set("parameters/IdleRun/blend_amount", Velocity.Length() != 0 ? Velocity.Length() / 3 : 0);
		AnimationTree.Advance(delta);
	}

	private void _PlaySounds(double delta)
	{
		
		_TryPlayScream();
		//GD.Print(Velocity.Length());
		StepTime -= delta;
		if ((Steps.Playing == false && Velocity.Length() > 1f) || StepTime > 0)
		{
			// GD.Print(StepTime);
			if (!Steps.Playing)
			{
				StepTime = StepDuration;
				Steps.Play();
			}
		}

		else 
			Steps.Stop();
	}

	private void _TryPlayScream()
	{
		if (_timeElapsed > 2.90f && _timeFromLastScream < 0)
		{
			_timeFromLastScream = ScreamCooldown;
			if (Scream.Playing == false) Scream.Play();
		}
	}

	private void _UpdateDirection()
	{
		//Checking how much time since last was player seen by enemy 
		PathNavigationAgent3D.TargetPosition = Player.GlobalPosition;
		var nextLocation = PlayerNavigationAgent3D.GetNextPathPosition();

		if (!_isHunting && _timeElapsed <= 0)
		{
			if (CurrentLocation == new Vector3(0, 0, 0) || CurrentLocation.DistanceTo(GlobalPosition) < ReachedDistance || _stuckTime > MaxStuckTime)
			{
				var rand = new Random();
				var x = rand.Next((int)(Player.GlobalPosition.X - Generator.RenderDistanceInBlocks * Generator.BlockWidth),
					(int)(Player.GlobalPosition.X + Generator.RenderDistanceInBlocks * Generator.BlockWidth));
				var z = rand.Next((int)(Player.GlobalPosition.Z - Generator.RenderDistanceInBlocks * Generator.BlockDepth),
					(int)(Player.GlobalPosition.Z + Generator.RenderDistanceInBlocks * Generator.BlockDepth));
				PathNavigationAgent3D.TargetPosition = new Vector3(x, 1, z);
				_newGlobalPosition = PathNavigationAgent3D.GetNextPathPosition();;
				nextLocation = PathNavigationAgent3D.GetNextPathPosition();
				CurrentLocation = new Vector3(x, 1, z);
				_stuckTime = 0;
			}else
			{
				PathNavigationAgent3D.TargetPosition = CurrentLocation;
				_newGlobalPosition = PathNavigationAgent3D.GetNextPathPosition();;
				nextLocation = PathNavigationAgent3D.GetNextPathPosition();
				// As far as the path goes, the destination itself may be inside of a wall
				if (PathNavigationAgent3D.IsNavigationFinished()) CurrentLocation = Vector3.Zero;
			}

		}

		if (!IsInsideTree()) return;
		var currentLocation = GlobalTransform.Origin;
		// new velocity based on navigation agent that follows player and looks out for obstacles
		var newVelocity = (nextLocation - currentLocation).Normalized() * Speed;
		//GD.Print(newVelocity.Length());
		Velocity = Velocity.MoveToward(newVelocity, 0.25f);
		_newGlobalPosition = PathNavigationAgent3D.GetNextPathPosition();;
	}

	private void _Rotate()
	{
		var lookAtTransform = Transform.LookingAt(_newGlobalPosition, Vector3.Up);
		GlobalTransform = new Transform3D(Basis.Identity, GlobalTransform.Origin);
		GlobalTransform = lookAtTransform;
		// keep the enemy from spinning around its own	axis (Y-axis)
		this.GlobalRotation = new Vector3(0, this.GlobalRotation.Y, 0);
	}

	private void _UpdateTargetLocation(Vector3 targetLocation)
	{
		PlayerNavigationAgent3D.TargetPosition = targetLocation;
	}

	private void _on_to_player_navigation_agent_target_reached()
	{
		// The target is where the player was last seen, they may be gone by now
		if (!_isHunting) return;
		GetTree().ChangeSceneToFile("res://Scenes/Menu.tscn");
	}
}
