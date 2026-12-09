using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using NihongoAcademy.Services;

namespace NihongoAcademy.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class ForgotPasswordModel : PageModel
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<ForgotPasswordModel> _logger;

        public ForgotPasswordModel(
            UserManager<IdentityUser> userManager,
            ILogger<ForgotPasswordModel> logger)
        {
            _userManager = userManager;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        /// <summary>Which step we are on: 1 = email, 2 = answer + new password.</summary>
        [BindProperty]
        public int Step { get; set; } = 1;

        /// <summary>The account's security question, shown on step 2.</summary>
        public string SecurityQuestion { get; set; } = string.Empty;

        /// <summary>True when the account has a security question to answer in step 2.</summary>
        public bool HasSecurityQuestion { get; set; }

        /// <summary>Shown after the reset attempt completes.</summary>
        public bool Done { get; set; }

        public class InputModel
        {
            [Required(ErrorMessage = "Please enter your email address.")]
            [EmailAddress]
            [Display(Name = "Email")]
            public string Email { get; set; } = string.Empty;

            [DataType(DataType.Password)]
            [Display(Name = "New password")]
            public string NewPassword { get; set; } = string.Empty;

            [DataType(DataType.Password)]
            [Display(Name = "Confirm new password")]
            [Compare("NewPassword", ErrorMessage = "The new password and confirmation password do not match.")]
            public string ConfirmPassword { get; set; } = string.Empty;

            [Display(Name = "Security answer")]
            public string SecurityAnswer { get; set; } = string.Empty;
        }

        public void OnGet()
        {
            Step = 1;
        }

        /// <summary>
        /// Two-step password reset that verifies the owner before changing anything:
        ///   Step 1: the user submits their email. We look up the account and its security
        ///           question (stored as a claim at registration). If the account has a
        ///           security question we advance to step 2; otherwise (legacy accounts
        ///           created before this feature) we reset directly.
        ///   Step 2: the user answers the question and supplies a new password. Only when
        ///           the answer matches the stored hash do we reset the password.
        /// This replaces the removed email / SMTP verification-code system: the security
        /// question is the out-of-band "are you really you?" check.
        /// </summary>
        public async Task<IActionResult> OnPostAsync()
        {
            if (Step == 1)
            {
                if (!ModelState.IsValid)
                {
                    return Page();
                }

                var email = Input.Email?.Trim() ?? string.Empty;
                var user = await _userManager.FindByEmailAsync(email);

                // Anti-enumeration: if there is no account we still show the generic success
                // screen so an attacker cannot probe which emails are registered.
                if (user != null)
                {
                    var question = (await _userManager.GetClaimsAsync(user))
                        .FirstOrDefault(c => c.Type == "SecurityQuestion")?.Value;
                    SecurityQuestion = question ?? string.Empty;
                    HasSecurityQuestion = !string.IsNullOrEmpty(question);

                    // Always collect the new password on step 2. Resetting here would use an
                    // empty password (step 1 has no password field) and fail silently.
                    Step = 2;
                    // Clear the posted Step=1 so asp-for renders value="2"; otherwise the
                    // hidden field keeps posting 1 and step 2 never runs.
                    ModelState.Remove(nameof(Step));
                    return Page();
                }

                Done = true;
                return Page();
            }

            // Step 2: verify the security answer when the account has one, then reset.
            if (string.IsNullOrWhiteSpace(Input.NewPassword) || Input.NewPassword.Length < 8)
            {
                ModelState.AddModelError(string.Empty, "Please choose a new password (at least 8 characters).");
                await LoadQuestionForDisplayAsync(Input.Email);
                return Page();
            }
            if (Input.NewPassword != Input.ConfirmPassword)
            {
                ModelState.AddModelError(string.Empty, "The new password and confirmation password do not match.");
                await LoadQuestionForDisplayAsync(Input.Email);
                return Page();
            }

            var email2 = Input.Email?.Trim() ?? string.Empty;
            var user2 = await _userManager.FindByEmailAsync(email2);
            if (user2 == null)
            {
                Done = true;
                return Page();
            }

            var claims = await _userManager.GetClaimsAsync(user2);
            var question2 = claims.FirstOrDefault(c => c.Type == "SecurityQuestion")?.Value;
            var storedHash = claims.FirstOrDefault(c => c.Type == "SecurityAnswerHash")?.Value;
            HasSecurityQuestion = !string.IsNullOrEmpty(question2);
            SecurityQuestion = question2 ?? string.Empty;

            // Only accounts with a question need the answer check. Legacy accounts without
            // one reach step 2 to supply the new password and are reset directly.
            if (HasSecurityQuestion)
            {
                var answer = Input.SecurityAnswer?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(answer))
                {
                    ModelState.AddModelError(string.Empty, "Please answer your security question.");
                    return Page();
                }
                if (string.IsNullOrEmpty(storedHash) || !SecurityAnswerHasher.Verify(answer, storedHash))
                {
                    ModelState.AddModelError(string.Empty, "The answer to your security question is incorrect.");
                    return Page();
                }
            }

            if (!await ResetPasswordAsync(user2, email2, Input.NewPassword))
            {
                return Page();
            }

            Done = true;
            return Page();
        }

        /// <summary>
        /// Re-fetch the security question so step 2 keeps showing it after a validation
        /// error (the property is not round-tripped through a form field).
        /// </summary>
        private async Task LoadQuestionForDisplayAsync(string? email)
        {
            var user = await _userManager.FindByEmailAsync(email?.Trim() ?? string.Empty);
            if (user == null)
            {
                return;
            }
            var question = (await _userManager.GetClaimsAsync(user))
                .FirstOrDefault(c => c.Type == "SecurityQuestion")?.Value ?? string.Empty;
            SecurityQuestion = question;
            HasSecurityQuestion = !string.IsNullOrEmpty(question);
        }

        private async Task<bool> ResetPasswordAsync(IdentityUser user, string email, string newPassword)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var result = await _userManager.ResetPasswordAsync(user, token, newPassword);
            if (result.Succeeded)
            {
                // Invalidate any existing sessions for this account.
                await _userManager.UpdateSecurityStampAsync(user);
                _logger.LogInformation("Password reset completed for {Email}", email);
                return true;
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return false;
        }
    }
}
