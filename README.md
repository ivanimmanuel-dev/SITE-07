# FiveStack — Unit Testing

## Project
FiveStack — CSCN72030 Software Development Life Cycle Project

## T02 — Repository and Build Checks

The solution includes an MSTest project named `FiveStack.Tests` to support automated unit testing.

### Unit Tests
Three tests verify the SRS temperature-alarm boundary: 29 and 30 degrees Celsius are normal; 31 degrees Celsius triggers the alarm. The alarm threshold is strictly above 30 degrees Celsius.

### Verification
- Run `dotnet test FiveStack.slnx --configuration Release` to build and execute the tests.
- All three boundary tests passed locally using .NET SDK 10.0.403.
- GitHub Actions runs restore, Release build and unit tests on pull requests targeting `master` and pushes to `master`.
