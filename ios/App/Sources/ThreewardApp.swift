import SwiftUI
import UIKit.UIGestureRecognizerSubclass

@main
struct ThreewardApp: App {
    @UIApplicationDelegateAdaptor private var delegate: AppDelegate
    @StateObject private var vault = PhoneVault()
    @Environment(\.scenePhase) private var scenePhase
    @State private var covered = false

    var body: some Scene {
        WindowGroup {
            Group {
                if vault.isOpen && !vault.choosingWaysIn {
                    VaultView()
                } else {
                    UnlockView()
                }
            }
            .environmentObject(vault)
            // iOS takes the app-switcher snapshot around .inactive, which can catch the
            // credential list before SwiftUI has swapped screens. Cover it rather than lock
            // early - locking at .inactive would fight the Face ID sheet and the file picker.
            .overlay { if covered { Color("Void").ignoresSafeArea() } }
            .background(TouchWatcher { vault.touched() })
            // VoiceOver's own taps and swipes do not reach the app as touches, but what it reads out does.
            .onReceive(NotificationCenter.default.publisher(for: UIAccessibility.elementFocusedNotification)) { _ in vault.touched() }
            // Starts when the vault opens, or when a question shows names from one, and is cancelled when that is gone.
            .task(id: vault.isOpen || vault.question != nil) {
                if vault.isOpen || vault.question != nil { try? await vault.lockWhenLeftAlone() }
            }
        }
        .onChange(of: scenePhase) { phase in
            covered = phase != .active
            if phase == .background { vault.lock() }
        }
    }
}

/// Sees every touch in the app's window and takes none of them. The view is empty: it only finds the window.
struct TouchWatcher: UIViewRepresentable {
    let onTouch: @MainActor () -> Void

    func makeUIView(context: Context) -> Finder {
        let finder = Finder()
        finder.watcher.onTouch = onTouch
        return finder
    }

    func updateUIView(_ finder: Finder, context: Context) {}

    final class Finder: UIView {
        let watcher = Watcher()

        override func didMoveToWindow() { window?.addGestureRecognizer(watcher) }
    }

    final class Watcher: UIGestureRecognizer {
        var onTouch: @MainActor () -> Void = {}

        override func touchesBegan(_ touches: Set<UITouch>, with event: UIEvent) {
            onTouch()
            state = .failed
        }
    }
}

final class AppDelegate: NSObject, UIApplicationDelegate {
    /// Only Apple's own keyboard in this app. Others can send what is typed to whoever made them, and
    /// here that would be the 12 words.
    func application(
        _ application: UIApplication, shouldAllowExtensionPointIdentifier point: UIApplication.ExtensionPointIdentifier
    ) -> Bool {
        point != .keyboard
    }
}
