# AR Museum — Unity Client Documentation

---

# 1. Project Overview

## 1.1 Background

Traditional museum exhibit labels are static — visitors can only read text passively, which makes the experience feel flat and disconnected.

**AR Museum** is a mobile augmented reality (AR) guide app built specifically for the Narrow Gauge Railway Museum, running on Android devices. Visitors simply point their phone at the marker card next to an exhibit, and the app instantly recognizes it and overlays the exhibit's title, images, and description on screen — a true "scan to learn" experience.

This document covers the Unity client side of the project. The backend service (Node.js + Express + MongoDB) handles exhibit data storage and exposes a REST API, along with an admin panel for museum staff to update exhibit content at any time. When content is updated, visitors will be prompted automatically on their next scan — no need to republish the app.

## 1.2 Features

| Feature | Description |
|---------|-------------|
| AR Marker Recognition | Uses Vuforia Cloud Recognition to identify marker images placed next to exhibits |
| Hotspot Display | Shows interactive hotspot buttons on screen after a successful recognition |
| Exhibit Data Download | Downloads exhibit info from the server on first scan and caches it locally |
| Preview Card | Automatically pops up a preview card (title + image carousel) when a cached exhibit is scanned again |
| Detail Page | Opens a full detail page with the exhibit's description and image carousel when the hotspot is tapped |
| Image Caching | Downloaded images are saved to local storage; subsequent visits load from cache to save bandwidth |
| Update Detection | Silently checks the server for new content when the detail page opens, and notifies the user if an update is available |
| Silent Update | If the user chooses "Update Later", the new content is applied automatically in the background when they close the detail page |

## 1.3 Tech Stack

| Technology | Description |
|------------|-------------|
| Unity 2022.x LTS | Game engine used as the AR app development platform |
| C# | Primary scripting language |
| Vuforia Engine | AR framework — Cloud Recognition is used for image-based target detection |
| Unity UI + TextMesh Pro | UI rendering |
| UnityWebRequest | Unity's built-in HTTP library for all network requests |

## 1.4 External Dependencies

| Dependency | How to Get | Purpose |
|------------|------------|---------|
| Vuforia Engine | Vuforia Developer Portal / Unity Package Manager | Cloud Recognition AR |
| TextMesh Pro | Unity built-in package | High-quality UI text rendering |

## 1.5 Project Structure

```
ARMuseum/
├── Assets/
│   ├── Scripts/
│   │   ├── Controller/
│   │   │   ├── CloudMarkerTracker.cs        # Main AR flow controller
│   │   │   ├── HotspotController.cs         # Hotspot interaction controller (MVC Controller)
│   │   │   └── ExhibitUpdateController.cs   # Content update flow controller
│   │   ├── Model/
│   │   │   ├── ExhibitData.cs               # Exhibit data model (maps to server JSON)
│   │   │   └── HotspotModel.cs              # Hotspot state and config (MVC Model)
│   │   ├── View/
│   │   │   ├── HotspotView.cs               # Hotspot visuals and animations (MVC View)
│   │   │   ├── PreviewCard.cs               # Preview card view
│   │   │   ├── DetailPage.cs                # Detail page view
│   │   │   ├── ImageViewer.cs               # Full-screen image viewer
│   │   │   ├── UpdateDialog.cs              # Update prompt dialog
│   │   │   └── ScreenSpaceHotspotPositioner.cs  # Maps AR world coordinates to screen position
│   │   ├── Service/
│   │   │   ├── APIManager.cs                # HTTP request wrapper (Singleton)
│   │   │   ├── LocalDatabase.cs             # Local file storage (Singleton)
│   │   │   └── ImageCacheService.cs         # Image caching service (Singleton)
│   │   └── UI/
│   │       └── RoundedCardWithArrow.cs      # Custom rounded card UI component
│   ├── Prefab/                              # Unity prefab assets
│   ├── Scenes/                             # Scene files
│   └── Resources/                          # Runtime resources
├── ProjectSettings/
└── README.md                               # This document
```

## 1.6 Local Storage Structure

The client caches exhibit data under Unity's persistent data path (`Application.persistentDataPath`):

```
{persistentDataPath}/
├── exhibits/
│   └── exhibit_{targetId}.json     # Active exhibit data
├── pending/
│   └── exhibit_{targetId}.json     # Downloaded but not yet applied update data
└── images/
    ├── {targetId}_image0.jpg       # Cached exhibit images (named by index)
    ├── {targetId}_image1.jpg
    └── ...
```

The `pending/` folder is central to the update mechanism: new content is written here first, and only moved into `exhibits/` after the user confirms or closes the detail page. This prevents overwriting content while the user is actively reading it.

## 1.7 Development Milestones

| Phase | Work | Status |
|-------|------|--------|
| Phase 1 | Research: Vuforia Cloud Recognition integration and testing | Done |
| Phase 2 | Core AR recognition flow (CloudMarkerTracker) | Done |
| Phase 3 | Hotspot MVC module design and implementation | Done |
| Phase 4 | Local cache system (LocalDatabase + ImageCacheService) | Done |
| Phase 5 | Detail page (DetailPage) and image carousel animations | Done |
| Phase 6 | Backend API integration and testing | Done |
| Phase 7 | Content update mechanism (ExhibitUpdateController + UpdateDialog) | Done |
| Phase 8 | Testing, bug fixes, and documentation | In Progress |

---

# 2. Design Documentation

## 2.1 Overall Architecture

```
┌─────────────────────────────────────────────────────────┐
│                      Android Device                      │
│                                                         │
│  Camera ──▶ Vuforia Cloud Recognition                   │
│                      │ Recognition success → targetId   │
│                      ▼                                  │
│           ┌──────────────────────┐                      │
│           │  CloudMarkerTracker  │  ← Main controller   │
│           └──────┬───────┬───────┘                      │
│                  │       │                               │
│       ┌──────────┘       └──────────┐                   │
│       ▼                             ▼                   │
│  HotspotController        ExhibitUpdateController       │
│  (hotspot interaction)    (update detection)            │
│       │                             │                   │
│       ▼                             ▼                   │
│  HotspotView                   UpdateDialog             │
│  PreviewCard                                            │
│  DetailPage                                             │
│                                                         │
│  ┌────────────────────────────────────────────────┐    │
│  │                  Service Layer                   │    │
│  │  APIManager    LocalDatabase    ImageCache       │    │
│  │                                Service           │    │
│  └────────────────────────────────────────────────┘    │
└──────────────────────────┬──────────────────────────────┘
                           │ HTTP GET
                           ▼
              ┌────────────────────────┐
              │    Node.js Backend     │
              │  GET /get              │
              │  GET /check            │
              └────────────────────────┘
```

## 2.2 Layered Architecture (MVC + Service)

The client uses a clean MVC + Service layered architecture, with each layer having a clearly defined role:

| Layer | Responsibility | Classes |
|-------|---------------|---------|
| Model | Pure data containers; hold state and config; notify changes via events | `ExhibitData`, `HotspotModel` |
| View | Handles only rendering and animation; contains no business logic | `HotspotView`, `PreviewCard`, `DetailPage`, `UpdateDialog` |
| Controller | Coordinates Model and View; handles user interaction and business flow | `CloudMarkerTracker`, `HotspotController`, `ExhibitUpdateController` |
| Service | Wraps network requests and local storage; accessible globally as Singletons | `APIManager`, `LocalDatabase`, `ImageCacheService` |

`APIManager`, `LocalDatabase`, and `ImageCacheService` are all implemented as cross-scene Singletons using `DontDestroyOnLoad`, and can be accessed from any script via `.Instance`.

## 2.3 Hotspot MVC Design

The hotspot is the core interactive element in the AR scene and follows the MVC pattern fully.

### HotspotModel — State Machine

Holds all state data for a hotspot and notifies the Controller when state changes:

| State | Meaning | Visual Appearance |
|-------|---------|-------------------|
| `Gray` | First scan — no local cache yet | Gray + download icon |
| `Downloading` | Fetching exhibit data from server | Gray + progress ring |
| `Green` | Local cache available — ready to view | Green + tap icon |
| `Red` | Download failed — tap to retry | Red + download icon |
| `Hidden` | Not visible | — |

### HotspotController — Interaction Logic

Determines tap behavior based on the current state:

| Current State | Tap Behavior |
|--------------|-------------|
| `Gray` | Fires `OnRequestDownload` event to start downloading exhibit data |
| `Green` | Fires `OnHotspotClicked` event to open the detail page |
| `Red` | Resets state and triggers download again |
| `Downloading` | Tap is ignored |

### HotspotView — Visual Presentation

- Color, icon, and progress ring update in response to Controller instructions
- Breathing pulse animation: sine-wave scale change, one cycle every 2 seconds, scaling between 1.0x and 1.15x
- Tooltip bubble: fades in on first display → holds → fades out (prompting the user to tap)
- Hotspots are mounted as UI Images on a Screen Space Canvas

## 2.4 Full AR Recognition and UI Flow

`CloudMarkerTracker` is the app's main controller, responsible for connecting all modules together:

```
User points camera at exhibit
     │
     ▼
Vuforia OnNewSearchResult(targetId)
     │
     ├─ Same targetId already tracked → skip, no re-initialization
     │
     └─ New targetId
          │
          ├─ Exhibit found in LocalDatabase?
          │       ├─ No (first scan)  → Show gray hotspot, wait for user to tap and download
          │       └─ Yes (cached)    → Show green hotspot + auto-show preview card after 1 second
          │
          ▼
     User taps hotspot
          │
          ├─ Gray → GET /get?targetId=xxx
          │          ├─ Success → Save to local → Hotspot turns green → Show preview card
          │          └─ Failure → Hotspot turns red (user can retry)
          │
          └─ Green → Open DetailPage
                       │
                       ├─ Load from local cache: display title, images, description
                       ├─ Silently call GET /check?targetId=xxx in background
                       │     ├─ updatedAt matches → no action
                       │     └─ updatedAt differs → call GET /get for new data
                       │           └─ Save to pending/ → Show UpdateDialog
                       │                 ├─ "Update Now"   → Move pending/ to exhibits/ → Refresh page
                       │                 └─ "Update Later" → Apply silently when user exits detail page
                       │
                       └─ User closes detail page
                             └─ Silently apply any pending update data
                                → Restart cloud recognition, ready for next scan
```

## 2.5 Screen-Space Hotspot Positioning

Hotspots use a **Screen Space Overlay** Canvas rather than being attached directly to the AR target. This is intentional — Vuforia tracking can jitter slightly during fast movement, and attaching UI directly to a world-space object would make it shake noticeably.

`ScreenSpaceHotspotPositioner` projects the AR marker's world-space position to screen coordinates every frame, then converts that to a `RectTransform` position within the Canvas. The hotspot stays visually anchored to the marker while the Canvas ensures stable rendering.

## 2.6 Image Caching Strategy

Both `ImageCacheService` and `PreviewCard` follow a **Cache-First** strategy:

1. Check whether a cached image file exists locally
2. If yes → load directly from disk as a `Texture2D`, skipping the network entirely
3. If no → download via `UnityWebRequest`, save to disk, then load and return as `Texture2D`

Images are loaded one by one and displayed as soon as each one is ready, rather than waiting for all images to finish downloading. This way users see content as quickly as possible.

## 2.7 Content Update Mechanism

When museum staff update exhibit content through the admin panel, the server automatically updates the `updatedAt` timestamp. The client uses this field to check whether its local cache is still current:

1. When the detail page opens, the app calls `GET /check` in the background to fetch the server's latest `updatedAt`
2. It compares this with the value stored in the local JSON — if they differ, a new version is available
3. The app calls `GET /get` to download the complete updated data, writing it to `pending/` (without overwriting the data currently in use)
4. An `UpdateDialog` is shown, giving the user two options:
   - **Update Now**: move data from `pending/` to `exhibits/` and refresh the detail page immediately
   - **Update Later**: keep the data in `pending/`, and apply it silently when the user closes the detail page

---

# 3. API Reference

All network requests are made through `APIManager` (a Singleton), which uses Coroutines and `UnityWebRequest` internally. All requests have a uniform 10-second timeout.

**Backend Base URL** is configured in the Inspector on the GameObject that has `APIManager` attached:
- Local development: `http://localhost:5000`
- Production: `https://web-app-production-a5fe.up.railway.app`

---

## Endpoint 1: Get Full Exhibit Data

**When it's called:** When a user scans an exhibit for the first time (no local cache) and taps the gray hotspot to trigger a download.

**Request**

```
GET /get?targetId={targetId}
```

| Parameter | Type | Description |
|-----------|------|-------------|
| targetId | string | The unique exhibit ID returned by Vuforia after a successful recognition |

**Success Response**

```json
{
  "targetId": "abc123def456",
  "title": "Narrow Gauge Train No.7",
  "introduction": "This locomotive was built in 1923...",
  "images": [
    "https://res.cloudinary.com/xxx/image/upload/v1/exhibits/train7_0.jpg",
    "https://res.cloudinary.com/xxx/image/upload/v1/exhibits/train7_1.jpg"
  ],
  "updatedAt": "2024-06-01T12:00:00.000Z"
}
```

**How the client uses each field**

| Field | Client Usage |
|-------|-------------|
| `targetId` | Used to name the local cache file (`exhibit_{targetId}.json`) |
| `title` | Shown on the preview card and at the top of the detail page |
| `introduction` | Shown as the main body text on the detail page |
| `images` | Downloaded and cached in order; shown in the carousel on the detail and preview card |
| `updatedAt` | Stored in the local JSON; compared with the server value on next visit |

**Error Handling**

| Situation | Client Behavior |
|-----------|----------------|
| Response is `{}` or empty | Hotspot turns red; user can tap to retry |
| JSON parse failure | Hotspot turns red; error is logged |
| Network timeout or request failure | Hotspot turns red; user can tap to retry |

---

## Endpoint 2: Check Exhibit Version

**When it's called:** When a user opens the detail page for a cached exhibit. The request runs silently in the background to check whether new content is available, without fetching the full payload every time.

**Request**

```
GET /check?targetId={targetId}
```

| Parameter | Type | Description |
|-----------|------|-------------|
| targetId | string | Unique exhibit ID |

**Success Response**

```json
{
  "updatedAt": "2024-06-01T12:00:00.000Z"
}
```

**Exhibit Not Found (HTTP 404)**

```json
{
  "updatedAt": ""
}
```

**Client Logic**

- If `updatedAt` matches the local cache → no action
- If they differ → call Endpoint 1 to download the new data into `pending/`, then show the update dialog

**Error Handling**

| Situation | Client Behavior |
|-----------|----------------|
| Network timeout or request failure | Log a warning silently; do not notify the user; keep the current cached content |

---

## API Flow Summary

```
Scenario A — First Scan (no local cache):
  Marker recognized, user taps gray hotspot
    └─▶ GET /get?targetId=xxx
          ├─▶ Save JSON to exhibits/
          └─▶ Download and cache images to images/ in order

Scenario B — Return Scan (local cache exists):
  Marker recognized → green hotspot + preview card (from local cache)
  User taps hotspot → open DetailPage (from local cache)
    └─▶ GET /check?targetId=xxx  (silent background call)
          ├─ updatedAt matches → no action
          └─ updatedAt differs
               └─▶ GET /get?targetId=xxx
                     ├─▶ Save to pending/
                     └─▶ Show UpdateDialog
                           ├─ "Update Now"   → Move to exhibits/ → Refresh page
                           └─ "Update Later" → Apply silently when DetailPage closes
```

---

# 4. Deployment Guide

## 4.1 Requirements

| Tool | Version |
|------|---------|
| Unity Hub | Latest |
| Unity Editor | 2022.x LTS |
| Android SDK / JDK | Install via Unity Hub |
| Vuforia Engine | 10.x or compatible version |
| Android Device | Android 8.0 (API 26) or higher |

## 4.2 Vuforia Setup

1. Register an account at the [Vuforia Developer Portal](https://developer.vuforia.com/) and get a **License Key**
2. In Unity, open `Window → Vuforia Engine → Configuration` and enter the License Key along with the Cloud Database's Access Key and Secret Key

> Marker image uploads and targetId management are handled through the backend admin panel — no manual interaction with Vuforia Target Manager is needed on the client side.

## 4.3 Backend URL Configuration

Find the GameObject with `APIManager` attached in the Hierarchy, and set the **Base URL** field in the Inspector:

- Local development: `http://localhost:5000`
- Production: `https://web-app-production-a5fe.up.railway.app`

## 4.4 Android Build Steps

1. Go to `File → Build Settings` → select **Android** → click **Switch Platform**
2. Open `Player Settings` and confirm the following:
   - **Minimum API Level**: Android 8.0 (API 26)
   - **Scripting Backend**: IL2CPP
   - **Target Architecture**: ARM64
3. Connect an Android device with Developer Mode and USB Debugging enabled
4. Click **Build And Run** to build and deploy directly to the device

## 4.5 Notes

- Vuforia Cloud Recognition accuracy depends heavily on the quality of the marker image. Use images with rich textures and high contrast — avoid plain backgrounds or large text-only areas. You can check image quality ratings through the backend admin panel.
- All image caches are stored on the device. Uninstalling the app clears the cache, so the next scan will re-download everything.
- All HTTP requests have a 10-second timeout. Downloads may fail on slow networks, but users can tap the red hotspot to retry.
- The `updatedAt` field is managed automatically by the backend — it updates whenever staff edit exhibit content through the admin panel. The client only does a simple string comparison and doesn't need to worry about the format.
