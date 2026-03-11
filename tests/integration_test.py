import requests
import json
import os
import sys

# Base configuration
BASE_URL = "http://localhost:5000"  # Update with your test host URL
TEST_USER = {
    "identifier": "test@example.com",
    "password": "Password123!",
    "email": "test@example.com",
    "fullName": "Test User"
}

class AuthTestSuite:
    def __init__(self, base_url):
        self.base_url = base_url
        self.token = None
        self.refresh_token = None

    def log(self, message):
        print(f"[TEST] {message}")

    def run_tests(self):
        success = True
        try:
            self.test_register()
            self.test_login()
            self.test_refresh()
            self.test_logout()
            self.log("All integration tests passed!")
        except Exception as e:
            self.log(f"Test failed: {str(e)}")
            success = False
        return success

    def test_register(self):
        self.log("Testing Registration...")
        url = f"{self.base_url}/auth/register"
        resp = requests.post(url, json=TEST_USER)
        # Note: might fail if user already exists, which is fine for repeated runs
        if resp.status_code not in [200, 400]:
            raise Exception(f"Registration failed with code {resp.status_code}: {resp.text}")

    def test_login(self):
        self.log("Testing Login...")
        url = f"{self.base_url}/auth/login"
        payload = {"identifier": TEST_USER["identifier"], "password": TEST_USER["password"]}
        resp = requests.post(url, json=payload)
        data = resp.json()
        if not data.get("success"):
            raise Exception(f"Login failed: {data.get('errorMessage')}")
        self.token = data.get("accessToken")
        self.refresh_token = data.get("refreshToken")
        self.log("Login successful, token received.")

    def test_refresh(self):
        self.log("Testing Token Refresh...")
        url = f"{self.base_url}/auth/refresh"
        payload = {"refreshToken": self.refresh_token}
        resp = requests.post(url, json=payload)
        data = resp.json()
        if not data.get("success"):
            raise Exception(f"Refresh failed: {data.get('errorMessage')}")
        self.token = data.get("accessToken")
        self.log("Refresh successful.")

    def test_logout(self):
        self.log("Testing Logout...")
        url = f"{self.base_url}/auth/logout"
        payload = {"refreshToken": self.refresh_token}
        resp = requests.post(url, json=payload)
        if resp.status_code != 200:
            raise Exception(f"Logout failed with code {resp.status_code}")
        self.log("Logout successful.")

if __name__ == "__main__":
    host = sys.argv[1] if len(sys.argv) > 1 else BASE_URL
    suite = AuthTestSuite(host)
    if not suite.run_tests():
        sys.exit(1)
