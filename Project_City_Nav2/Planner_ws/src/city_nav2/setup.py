from glob import glob

from setuptools import find_packages, setup

package_name = 'city_nav2'

setup(
    name=package_name,
    version='0.1.0',
    packages=find_packages(exclude=['test']),
    data_files=[
        ('share/ament_index/resource_index/packages', ['resource/' + package_name]),
        ('share/' + package_name, ['package.xml']),
        ('share/' + package_name + '/launch', glob('launch/*.py')),
        ('share/' + package_name + '/config', glob('config/*.yaml')),
        ('share/' + package_name + '/maps', glob('maps/*')),
    ],
    install_requires=['setuptools'],
    zip_safe=True,
    maintainer='student1',
    maintainer_email='student@example.com',
    description='Nav2 global planner integration for the Unity urban driving simulation.',
    license='MIT',
    entry_points={
        'console_scripts': [
            'route_planner = city_nav2.route_planner:main',
        ],
    },
)
