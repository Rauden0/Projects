import 'package:firebase_auth/firebase_auth.dart';
import 'package:flutter/material.dart';
import 'package:tes/auth/auth_service.dart';
import 'package:tes/services/ioc_container.dart';
import 'package:tes/widgets/page_template.dart';

const SPACER_SIZE = 16.0;

class LoginPage extends StatefulWidget {
  const LoginPage({super.key});

  @override
  State<LoginPage> createState() => _LoginPageState();
}

class _LoginPageState extends State<LoginPage> {
  final TextEditingController emailController = TextEditingController();
  final TextEditingController passwordController = TextEditingController();
  final AuthService _authService = get<AuthService>();
  String? errorMessage;
  bool isLoading = false;
  @override
  void dispose() {
    emailController.dispose();
    passwordController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return PageTemplate(
      title: "DM Companion",
      child: Padding(
        padding: const EdgeInsets.all(40.0),
        child: Center(
          child: _buildLoginForm(),
        ),
      ),
    );
  }

  Widget _buildLoginForm() {
    return SizedBox(
      width: 600,
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            "Welcome!",
            textAlign: TextAlign.center,
            style: const TextStyle(fontSize: 24, fontWeight: FontWeight.bold),
          ),
          const SizedBox(height: 2 * SPACER_SIZE),
          _buildTextField(
            controller: emailController,
            labelText: "Email",
            keyboardType: TextInputType.emailAddress,
          ),
          const SizedBox(height: SPACER_SIZE),
          _buildTextField(
            controller: passwordController,
            labelText: "Password",
            obscureText: true,
          ),
          if (errorMessage != null) ...[
            const SizedBox(height: SPACER_SIZE),
            Text(
              errorMessage!,
              style: const TextStyle(color: Colors.red),
              textAlign: TextAlign.center,
            ),
          ],
          const SizedBox(height: 2 * SPACER_SIZE),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              _buildLoginButton(),
              const SizedBox(width: SPACER_SIZE),
              _buildSignUpButton(),
            ],
          ),
        ],
      ),
    );
  }

  Widget _buildTextField({
    required TextEditingController controller,
    required String labelText,
    bool obscureText = false,
    TextInputType? keyboardType,
  }) {
    return TextField(
      controller: controller,
      obscureText: obscureText,
      keyboardType: keyboardType,
      decoration: InputDecoration(
        labelText: labelText,
        border: const OutlineInputBorder(),
      ),
    );
  }

  Future<void> _submit(
      Future<User?> Function(String email, String password) action) async {
    final email = emailController.text.trim();
    final password = passwordController.text.trim();
    if (email.isEmpty || password.isEmpty) {
      setState(() {
        errorMessage = "Please fill in both email and password.";
      });
      return;
    }

    setState(() {
      isLoading = true;
      errorMessage = null;
    });

    String? error;
    try {
      // the page is replaced by itself once somebody is signed in
      await action(email, password);
    } on FirebaseAuthException catch (e) {
      error = authErrorMessage(e.code);
    } catch (e) {
      error = authErrorMessage(null);
    }
    if (error == null || !mounted) return;
    setState(() {
      errorMessage = error;
      isLoading = false;
    });
  }

  Widget _buildLoginButton() {
    return _buildSubmitButton(
      icon: Icons.login,
      label: "Sign In",
      onPressed: () => _submit(_authService.signIn),
    );
  }

  Widget _buildSignUpButton() {
    return _buildSubmitButton(
      icon: Icons.person_add,
      label: "Sign Up",
      onPressed: () => _submit(_authService.signUp),
    );
  }

  Widget _buildSubmitButton({
    required IconData icon,
    required String label,
    required VoidCallback onPressed,
  }) {
    return OutlinedButton.icon(
      icon: Icon(icon),
      onPressed: isLoading ? null : onPressed,
      label: Padding(
        padding: const EdgeInsets.all(16.0),
        child: isLoading
            ? const CircularProgressIndicator()
            : Text(label, style: TextStyle(fontSize: 16)),
      ),
    );
  }
}

/// What to tell the user about a [FirebaseAuthException] code.
String authErrorMessage(String? code) {
  return switch (code) {
    'invalid-credential' ||
    'wrong-password' ||
    'user-not-found' =>
      'Invalid email or password. Please try again.',
    'invalid-email' => 'This is not a valid email address.',
    'email-already-in-use' => 'This email already has an account. Sign in.',
    'weak-password' => 'The password must have at least 6 characters.',
    'network-request-failed' => 'No connection. Please try again later.',
    'too-many-requests' => 'Too many attempts. Please try again later.',
    _ => 'An error occurred. Please try again.',
  };
}
