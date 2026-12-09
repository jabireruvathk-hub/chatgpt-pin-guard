import Foundation
import LocalAuthentication

// Authentication occurs only after the user presses the device-authentication button.
let context = LAContext()
context.localizedCancelTitle = "Use guard PIN"
var error: NSError?
guard context.canEvaluatePolicy(.deviceOwnerAuthentication, error: &error) else { exit(2) }
context.evaluatePolicy(.deviceOwnerAuthentication, localizedReason: "Unlock Desktop Privacy for ChatGPT") { verified, _ in
    exit(verified ? 0 : 1)
}
RunLoop.main.run()
