# Marble on Plate Game - Unity Package

A Unity-based experimental game where players control the lateral position of a platform with a ball on it, attempting to keep the ball balanced on the platform. Originally designed for gait research experiments where platform position is linked to pelvis position during walking.

## Overview

This package implements a physics-based marble balancing game with the following key features:

- **Real-time Physics Simulation**: Accurate marble physics with friction, gravity, and platform dynamics
- **Adaptive Difficulty System**: Level-based progression that adjusts platform shape complexity
- **Robust Input Handling**: Gap synthesis to handle frame drops and CPU hangs
- **Data Tracking**: Comprehensive logging system using UXF (Unity Experiment Framework)
- **Modular Design**: Easily replaceable input sources and customizable game parameters

// ... existing code ...

## Example Scene Testing

![Game Screenshot](pictures/game.png)

The included `SampleScene.unity` provides a ready-to-test setup with the following configuration:

### Scene Configuration
- **PlateController**: Disabled (manual transform control)  
- **MarblePhysicsSimulation**: `useUDP` set to `false` (uses Unity Time.time instead of UDP timing)

> Note: to test things without the udp package, you may need to comment out some of this code so that the code can compile.

### Testing the Game

1. **Start the Scene**: Open `SampleScene.unity` and enter Play mode

2. **Spawn the Ball**: 
   - Navigate to the `Task` GameObject in the hierarchy
   - Find the `PelvisControlGameManager` component  
   - Click the **"Start Game"** button in the inspector
   - This spawns the ball above the platform and begins the redrop sequence

3. **Control the Platform**:
   - Select the `Plate` GameObject in the hierarchy
   - Manually adjust the **Transform Position X** value in the inspector
   - Watch how the ball responds to platform movement in real-time

4. **Observe Physics**:
   - The ball will roll based on platform tilt and position
   - Try different movement patterns to see friction and momentum effects
   - When the ball escapes the platform edges, it will automatically respawn

### Integration with Custom Input

This manual control setup demonstrates how platform position can be

## Core Components

### Game Management

#### `PelvisControlGameManager.cs` 
**Main game controller** that handles:
- Game state management (Started/Paused/Stopped)
- Score and level tracking
- UDP input integration for pelvis position
- Game flow events (start, pause, reset)
- Pelvis position processing with gain and offset controls

```csharp
// Key properties
public float Score { get; private set; }
public int Level { get; private set; }
public float CurrentPelvisPosition { get; private set; }
public GameState State => state;
```

#### `LevelManager.cs`
**Difficulty progression system** that:
- Defines difficulty levels as float values (typically controlling bowl arc degrees)
- Manages level advancement based on performance
- Updates platform shape based on current difficulty
- Configurable level generation with start/end parameters

### Platform Control

#### `PlateController.cs`
**Platform visualization controller** that:
- Moves the platform based on pelvis position input
- Applies movement gain and positional offsets
- Provides manual control override for testing
- Tracks relative position from start point

#### `GapSynth.cs`
**Frame stability system** that:
- Handles missing frames and CPU hangs gracefully
- Synthesizes intermediate frames using constant velocity interpolation
- Prevents simulation instability during performance drops
- Configurable gap tolerance and maximum gap duration

### Physics Simulation

#### `MarblePhysicsSimulation.cs`
**Core physics engine** featuring:
- Accurate marble dynamics with friction coefficients (static/dynamic)
- Slope-based physics calculations
- Escape detection and ball respawn system
- Integration with platform kinematics
- Ball trajectory calculation during escapes

```csharp
// Key physics parameters
public float mu_d = 0.03f;     // Dynamic friction
public float mu_s = 0.05f;     // Static friction
public float d = 0.0f;         // Viscous damping
public float g = 9.81f;        // Gravity
```

### Shape Generation

#### `CircularProfileShape.cs`
**Mathematical shape definition** that:
- Defines circular arc profiles with configurable parameters
- Supports straight ramps at arc endpoints
- Provides geometric calculations (position, slope, inverse mapping)
- Parameterized by radius, arc degrees, and ramp length

#### `ShapeGenerator.cs`
**Mesh generation system** that:
- Converts mathematical profiles into 3D meshes
- Creates hollow shell geometry with configurable thickness
- Generates proper UV coordinates and normals
- Updates mesh in real-time based on difficulty changes

## Data Tracking (UXF Integration)

The `/UXF/` folder contains specialized trackers for experiment data collection:

- **`SimulationTracker.cs`**: Records simulation steps and physics data
- **`MarbleOnPlateTracker.cs`**: Tracks game-specific metrics and events
- **`MarbleGameLevelTracker.cs`**: Monitors level progression and difficulty changes

## Resources

The `/Resources/` folder includes:

- **Ball/Puck Prefabs**: Pre-configured marble objects with materials
- **Platform Materials**: PBR materials from [Unity Asset Store PBR Materials Sampler Pack](https://assetstore.unity.com/packages/2d/textures-materials/pbr-materials-sampler-pack-40112)
- **Mesh Assets**: 3D models for platform components

## Setup Instructions

### Basic Setup

1. **Import the Package**: Add all scripts to your Unity project
2. **Create Game Object Hierarchy**:
   ```
   GameManager (PelvisControlGameManager)
   ├── Platform (PlateController, ShapeGenerator, MarblePhysicsSimulation)
   │   └── Shape (CircularProfileShape)
   └── LevelManager
   ```

3. **Configure UDP Input**: 
   - Assign UDP interface component to `PelvisControlGameManager`
   - Set `pelvisPosName` and `lokomatTimeName` to match your UDP data fields

4. **Set Physics Parameters**:
   - Adjust friction coefficients in `MarblePhysicsSimulation`
   - Configure ball radius and escape parameters
   - Set platform movement gain in `PlateController`

### Difficulty Configuration

1. **Level Setup**:
   ```csharp
   // In LevelManager inspector
   lStart = 0.3f;    // Easiest level (larger arc)
   lEnd = 0.0f;      // Hardest level (smaller arc)
   nLevels = 10;     // Number of difficulty levels
   ```

2. **Generate Levels**: Use the context menu "GenerateLevels" in `LevelManager`

### Input Alternatives

To replace UDP input with alternative sources:

1. **Modify `PelvisControlGameManager.cs`**:
   ```csharp
   private void FixedUpdate()
   {
       if (state != GameState.Started) return;
       
       // Replace UDP calls with your input source
       CurrentSimulationTime = Time.time;
       CurrentPelvisPosition = YourInputSource.GetPosition();
   }
   ```

## Game Flow

1. **Initialization**: Game starts in stopped state
2. **Game Start**: Ball spawns and begins redrop sequence
3. **Active Play**: Player controls platform to keep ball balanced
4. **Scoring**: Points accumulated based on time ball stays on platform
5. **Level Progression**: Difficulty increases based on performance
6. **Ball Escape**: When ball falls off, redrop sequence begins
7. **Continuous Play**: Game continues until manually stopped

## Events System

The game uses Unity Events for loose coupling:

```csharp
// Game state events
OnGameStart, OnGamePaused, OnGameResumed, OnGameStopped, OnGameReset

// Scoring events  
OnPointsAdded, OnChangeScore, OnAdvanceLevel, OnChangeLevel
```

## Dependencies

- **Unity 2020.3+** (uses newer serialization features)
- **UXF (Unity Experiment Framework)** for data tracking - remove UXF folder if you dont need this
- **UDP Integration Package** for real-time input (or alternative input source)