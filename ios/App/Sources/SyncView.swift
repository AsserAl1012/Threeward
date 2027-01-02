import PassVaultKit
import SwiftUI
import UIKit

/// These are missing in a vault that came in, or older there. May they go?
final class Question {
    let lost: [Entry]
    private let answered = DispatchSemaphore(value: 0)
    private var goOn: Bool?

    init(_ lost: [Entry]) { self.lost = lost }

    func answer(_ goOn: Bool?) {
        self.goOn = goOn
        answered.signal()
    }

    func wait() throws -> Bool {
        answered.wait()
        guard let goOn else { throw CancellationError() }
        return goOn
    }
}

/// The same for a vault that came in over Bluetooth and for one brought over as a file. Not an alert: that would lie
/// over the cover in the app switcher, with the names in it.
@MainActor
struct MayGo: View {
    @EnvironmentObject private var vault: PhoneVault
    let question: Question

    private let title = "Your computer's vault has less"
    private var names: String {
        question.lost.prefix(5).map(\.name).joined(separator: ", ") + (question.lost.count > 5 ? " and \(question.lost.count - 5) more" : "")
    }

    var body: some View {
        VStack(spacing: 24) {
            Text(title).font(.title3)
            Text("This phone has something that is missing there, or older there: \(names). If you take the computer's vault, that is gone from this phone.")
            Button("Keep this one") { vault.answer(false) }
                .buttonStyle(MainButton())
            Button("Take it anyway", role: .destructive) { vault.answer(true) }
                .buttonStyle(QuietButton())
        }
        .multilineTextAlignment(.center)
        .onAppear { UIAccessibility.post(notification: .announcement, argument: title) }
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
        if percent < 0 { return "Press Sync phone in Threeward on your computer." }
        return percent == 0 ? "Press Allow on your computer." : "Getting your vault..."
    }

    var body: some View {
        ScrollView {
            VStack(spacing: 24) {
                if let question = vault.question {
                    MayGo(question: question)
                } else {
                    Text(says)
                        .font(.title3)
                        .foregroundStyle(problem.isEmpty ? Color.primary : .red)

                    if done {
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
}
