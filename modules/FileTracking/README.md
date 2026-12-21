# File Tracking Module

**Namespace:** `HereticalSolutions.FileTracking`

## Overview

Watch file system for changes, track file metadata with `.gmeta` files, and detect actual content changes via hash-based detection. Designed for asset pipelines, codegen change detection, and general file monitoring.

## Features

- **File System Watching:** Monitors directories for file changes (create/modify/delete/move)
- **Hash-Based Detection:** Detects actual content changes, not just write timestamps
- **Metadata Management:** Automatic `.gmeta` file creation and management
- **Debouncing:** Prevents duplicate events during rapid file changes
- **Pattern Matching:** Ignore specific files via patterns (e.g., `*.Helper.scriban`, `*.g.*.cs`)
- **Event Callbacks:** Rich events with metadata for all file operations
- **Configurable:** Custom metadata fields, extensions, ignore patterns

## Quick Start

```csharp
using HereticalSolutions.FileTracking;

var tracker = new FileTracker();
var settings = new FileTrackerSettings
{
    TrackedExtensions = new[] { "cs", "scriban" },
    MetadataExtension = ".gmeta",
    AutoGenerateMetadata = true
};

// Listen to events
tracker.OnFileCreated += e => Console.WriteLine($"Created: {e.FilePath}");
tracker.OnFileModified += e => Console.WriteLine($"Modified: {e.FilePath}");

// Start watching
tracker.StartWatching("./SourceCode", settings);

// Scan existing files and create metadata
tracker.ScanAndInitialize();
```

## Usage

### Basic Watching

```csharp
var tracker = new FileTracker();
tracker.OnFileModified += OnFileChanged;
tracker.StartWatching("./MyProject", new FileTrackerSettings());
```

### Check if File Changed

```csharp
if (tracker.HasFileChanged("MyClass.cs"))
{
    Console.WriteLine("File has changed since last check");
}
```

### Get/Update Metadata

```csharp
// Get metadata
var metadata = tracker.GetMetadata("MyClass.cs");
Console.WriteLine($"Hash: {metadata.FileHash}");
Console.WriteLine($"Modified: {metadata.LastModified}");

// Update with custom data
tracker.UpdateMetadata("MyClass.cs", new Dictionary<string, object>
{
    ["templateHash"] = "abc123",
    ["generatedFiles"] = new[] { "MyClass.g.cs" }
});
```

### Ignore Patterns

```csharp
var settings = new FileTrackerSettings
{
    IgnorePatterns = new[]
    {
        "*.Helper.scriban",  // Ignore helper templates
        "*.g.*.cs",          // Ignore generated files
        "*.tmp"              // Ignore temp files
    }
};
```

### Explicitly Ignored Files

```csharp
var settings = new FileTrackerSettings
{
    ExplicitlyIgnoredFiles = new HashSet<string>
    {
        "/path/to/ignored/file.cs"
    }
};
```

## Settings

```csharp
public class FileTrackerSettings
{
    // File extensions to track (null = all)
    public string[] TrackedExtensions { get; set; }
    
    // Metadata file extension (default: ".gmeta")
    public string MetadataExtension { get; set; } = ".gmeta";
    
    // Metadata definition
    public MetadataDefinition MetadataDefinition { get; set; }
    
    // Auto-generate metadata for new files
    public bool AutoGenerateMetadata { get; set; } = true;
    
    // Include subdirectories
    public bool Recursive { get; set; } = true;
    
    // Debounce delay in milliseconds
    public int DebounceDelay { get; set; } = 100;
    
    // Wildcard patterns to ignore
    public string[] IgnorePatterns { get; set; }
    
    // Explicitly ignored file paths
    public HashSet<string> ExplicitlyIgnoredFiles { get; set; }
}
```

## Metadata Definition

```csharp
var settings = new FileTrackerSettings
{
    MetadataDefinition = new MetadataDefinition
    {
        TrackFileHash = true,
        TrackModifiedDate = true,
        TrackFileSize = false,
        CustomFields = new Dictionary<string, object>
        {
            ["generatedBy"] = "CodegenSystem",
            ["version"] = "1.0"
        }
    }
};
```

## Events

All events receive a `FileChangeEvent` with:

```csharp
public class FileChangeEvent
{
    public ChangeType Type { get; set; }      // Created/Modified/Deleted/Moved
    public string FilePath { get; set; }      // Current file path
    public string OldFilePath { get; set; }   // Previous path (for Move)
    public FileMetadata Metadata { get; set; } // File metadata
}
```

**Available Events:**
- `OnFileCreated` - New file detected
- `OnFileModified` - File content changed (hash-based)
- `OnFileDeleted` - File removed
- `OnFileMoved` - File renamed/moved

## Use Cases

### Asset Pipeline (Unity-style .meta tracking)

```csharp
var tracker = new FileTracker();
tracker.OnFileCreated += e =>
{
    // Auto-generate .meta for new assets
    tracker.UpdateMetadata(e.FilePath, new Dictionary<string, object>
    {
        ["guid"] = Guid.NewGuid().ToString(),
        ["importSettings"] = GetImportSettings(e.FilePath)
    });
};

tracker.StartWatching("./Assets", new FileTrackerSettings
{
    MetadataExtension = ".meta"
});
```

### Codegen Change Detection

```csharp
var tracker = new FileTracker();

tracker.OnFileModified += e =>
{
    var metadata = tracker.GetMetadata(e.FilePath);
    
    if (e.FilePath.EndsWith(".scriban"))
    {
        // Template changed - regenerate all files using it
        RegenerateFromTemplate(e.FilePath);
    }
    else if (e.FilePath.EndsWith(".cs") && !e.FilePath.Contains(".g."))
    {
        // Source with attributes changed - regenerate
        RegenerateAttributedClass(e.FilePath);
    }
};

tracker.StartWatching("./SourceCode", new FileTrackerSettings
{
    IgnorePatterns = new[] { "*.g.*.cs", "*.Helper.scriban" }
});
```

## Metadata File Format

Files are stored as JSON with `.gmeta` extension:

```json
{
  "filePath": "/path/to/MyClass.cs",
  "fileHash": "a1b2c3d4...",
  "lastModified": "2026-03-11T03:46:00Z",
  "fileSize": 1234,
  "customData": {
    "templateHash": "e5f6g7h8...",
    "generatedFiles": ["MyClass.g.Sync.cs", "MyClass.g.Async.cs"]
  }
}
```

## Integration with Codegen

```csharp
// Track source files, templates, and generated files
var tracker = new FileTracker();

tracker.OnFileModified += e =>
{
    if (e.FilePath.EndsWith(".scriban") && !e.FilePath.Contains(".Helper"))
    {
        var metadata = tracker.GetMetadata(e.FilePath);
        
        // Check if hash changed
        if (tracker.HasFileChanged(e.FilePath))
        {
            // Trigger regeneration
            codeGenerator.GenerateFromTemplate(e.FilePath, ...);
            
            // Update metadata with new hash
            tracker.UpdateMetadata(e.FilePath);
        }
    }
};
```

## Cleanup

```csharp
// Stop watching and cleanup
tracker.StopWatching();
tracker.Dispose();
```

## How It Works

1. **FileSystemWatcher** monitors directory for OS-level events
2. **Debouncing** aggregates rapid changes (e.g., save operations)
3. **Hash Computation** (SHA256) detects actual content changes
4. **Pattern Matching** filters files via wildcards and explicit paths
5. **Metadata Files** store tracking data alongside source files
6. **Events** notify subscribers with rich change information

## Performance

- Minimal overhead: only tracks specified extensions
- Hash computation only on actual changes
- Debouncing prevents event storms
- Metadata cached in memory
- Async-safe with timer-based debouncing
