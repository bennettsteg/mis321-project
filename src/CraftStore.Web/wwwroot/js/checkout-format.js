// Checkout payment fields: type digits only and the spacing / slash appear on their own.
// Progressive enhancement only - the server accepts the same values typed by hand (DemoCard / CheckoutForm).
(function () {
  function digitsOnly(value) {
    return value.replace(/\D/g, "");
  }

  // "4242424242424242" -> "4242 4242 4242 4242" (up to 19 digits, the longest card number)
  function formatCardNumber(digits) {
    return digits.slice(0, 19).replace(/(\d{4})(?=\d)/g, "$1 ");
  }

  // "1227" -> "12/27". A first digit of 2-9 can only be a month, so "3" becomes "03/".
  // The slash is held back while deleting so Backspace can step past it instead of re-adding it.
  function formatExpiry(digits, deleting) {
    if (digits.length === 1 && digits > "1") digits = "0" + digits;
    digits = digits.slice(0, 4);
    if (digits.length < 2) return digits;
    if (digits.length === 2 && deleting) return digits;
    return digits.slice(0, 2) + "/" + digits.slice(2);
  }

  // Put the caret back after the same number of digits it followed before reformatting.
  function restoreCaret(input, digitsBeforeCaret) {
    var pos = 0;
    var seen = 0;
    while (pos < input.value.length && seen < digitsBeforeCaret) {
      if (/\d/.test(input.value[pos])) seen++;
      pos++;
    }
    input.setSelectionRange(pos, pos);
  }

  function attach(input, format, maxLength) {
    input.setAttribute("maxlength", String(maxLength));
    input.addEventListener("input", function (event) {
      var caret = input.selectionStart == null ? input.value.length : input.selectionStart;
      var digitsBeforeCaret = digitsOnly(input.value.slice(0, caret)).length;
      var deleting = !!event.inputType && event.inputType.indexOf("delete") === 0;
      var formatted = format(digitsOnly(input.value), deleting);
      if (formatted === input.value) return;
      input.value = formatted;
      // "03/" gained a digit the shopper never typed, so the caret belongs at the end.
      var atEnd = caret >= input.value.length - 1 || digitsBeforeCaret >= digitsOnly(formatted).length;
      if (atEnd) input.setSelectionRange(formatted.length, formatted.length);
      else restoreCaret(input, digitsBeforeCaret);
    });
  }

  document.querySelectorAll('[data-format="card-number"]').forEach(function (input) {
    attach(input, formatCardNumber, 23);
  });
  document.querySelectorAll('[data-format="card-expiry"]').forEach(function (input) {
    attach(input, formatExpiry, 5);
  });
})();
