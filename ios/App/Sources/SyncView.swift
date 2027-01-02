import PassVaultKit
import SwiftUI
import UIKit

/// The computer's vault lacks these. The sync waits for the answer.
final class Question {
    let lost: [Entry]
    private let answered = DispatchSemaphore(value: 0)
    private var goOn = false

    init(_ lost: [Entry]) { self.lost = lost }

    func answer(_ goOn: Bool) {
        self.goOn = goOn
        answered.signal()
    }

    /// This blocks, so never on the main thread.
    func wait() -> Bool {
        answered.wait()
        return goOn
    }
}

/// Gets the newest vault from the computer over Bluetooth. Starts by itself, and ends when this page goes: DESIGN.md, "Sync".
@MainActor
struct SyncView: View {
    @EnvironmentObject private var vault: PhoneVault
    @Environment(\.dismiss) private var dismiss
    @State private var tries = 0
    @State private var percent = -1   // until a computer has proved that it has this vault open
    @State private var done = false
    @State private var problem = ""

    private var says: String {
        if !problem.isEmpty { return problem }
        if done { return "This phone has the newest vault now." }
        if vault.question != nil { return "Your computer's vault has less" }
        if percent < 0 { return "Press Sync phone in Threeward on your computer." }
        return percent == 0 ? "Press Allow on your computer." : "Getting your vault..."
    }

    var body: some View {
        ScrollView {
            VStack(spacing: 24) {
                Text(says)
                    .font(.title3)
                    .foregroundStyle(problem.isEmpty ? Color.primary : .red)

                if let question = vault.question {
                    Text("This phone has something that is missing there, or older there: \(names(question.lost)). If you take the computer's vault, that is gone from this phone.")
                    Button("Keep this one") { vault.answer(false) }
                        .buttonStyle(MainButton())
                    Button("Take it anyway", role: .destructive) { vault.answer(true) }
                        .buttonStyle(QuietButton())
                } else if done {
                    Button("Done") { dismiss() }
                        .buttonStyle(MainButton())
                } else if !problem.isEmpty {
                    Button("Try again") {
                        (problem, percent) = ("", -1)
                        tries += 1
                    }
                    .buttonStyle(MainButton())
                } else if percent > 0 {
                    ProgressView(value: Double(percent), total: 100)
                } else {
                    ProgressView()
                }
            }
            .multilineTextAlignment(.center)
            .frame(maxWidth: .infinity)
            .padding(24)
        }
        .background(Color("Void"))
        .navigationTitle("Sync")
        .navigationBarTitleDisplayMode(.inline)
        .task(id: tries) { await sync() }
        .onDisappear { vault.endSync() }
        .onChange(of: says) { UIAccessibility.post(notification: .announcement, argument: $0) }
    }

    private func sync() async {
        // Awake, because a phone that switches its screen off locks the vault, and that ends the sync.
        UIApplication.shared.isIdleTimerDisabled = true
        defer { UIApplication.shared.isIdleTimerDisabled = false }
        do {
            try await vault.syncFromComputer { percent = $0 }
            done = true
        } catch {
            problem = error.localizedDescription
        }
    }

    private func names(_ lost: [Entry]) -> String {
        lost.prefix(5).map(\.name).joined(separator: ", ") + (lost.count > 5 ? " and \(lost.count - 5) more" : "")
    }
}
